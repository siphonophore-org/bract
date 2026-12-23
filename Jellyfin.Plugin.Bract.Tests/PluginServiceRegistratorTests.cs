using System;
using System.IO;
using Jellyfin.Plugin.Bract.Api;
using Jellyfin.Plugin.Bract.Providers;
using Jellyfin.Plugin.Bract.Services.Artwork;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.MediaSegments;
using MediaBrowser.Controller.Providers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The server builds everything the plugin adds from the services it registers.
/// </summary>
public sealed class PluginServiceRegistratorTests : IDisposable
{
    private readonly string _data = Directory.CreateTempSubdirectory("bract-services-").FullName;

    public void Dispose() => Directory.Delete(_data, recursive: true);

    private ServiceProvider Services()
    {
        var paths = Substitute.For<IApplicationPaths>();
        paths.DataPath.Returns(_data);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(paths);
        services.AddSingleton(Substitute.For<IMediaEncoder>());
        services.AddSingleton(Substitute.For<IMediaSegmentManager>());
        services.AddSingleton(Substitute.For<ILibraryManager>());
        services.AddSingleton(Substitute.For<IProviderManager>());
        services.AddSingleton(Substitute.For<IServerApplicationHost>());
        services.AddSingleton(Substitute.For<IConfigurationManager>());
        services.AddSingleton(Substitute.For<IHttpContextAccessor>());
        new PluginServiceRegistrator().RegisterServices(services, Substitute.For<IServerApplicationHost>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    [Theory]
    [InlineData(typeof(ConfigurationController))]
    [InlineData(typeof(ArtworkImageProvider))]
    [InlineData(typeof(ArtworkRemoteImageProvider))]
    public void EveryEntryPointCanBeBuilt(Type type)
    {
        using var services = Services();

        Assert.NotNull(ActivatorUtilities.CreateInstance(services, type));
    }

    [Fact]
    public void AServiceIsSharedAndClosedWithTheServer()
    {
        FramePoolService pool;
        using (var services = Services())
        {
            pool = services.GetRequiredService<FramePoolService>();
            Assert.Same(pool, services.GetRequiredService<FramePoolService>());
        }

        Assert.False(Directory.Exists(Path.Combine(_data, "bract", "frame-pool")) && Directory.GetFileSystemEntries(Path.Combine(_data, "bract", "frame-pool")).Length > 0);
    }
}
