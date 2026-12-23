using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    /// <summary>
    /// Makes the generator that draws a poster style. A generator holds the poster it is drawing, so every render gets
    /// its own, and only how to make one is kept.
    /// </summary>
    public sealed class PosterGeneratorFactory
    {
        // Every concrete generator in the assembly, keyed by the style it says it draws. Found rather than listed, so a
        // new design is a class and an enum value with nothing to remember to register.
        private static readonly Dictionary<PosterStyle, Func<ILoggerFactory, BasePosterGenerator>> Makers = Discover();

        private readonly ILoggerFactory _loggerFactory;
        private readonly ILogger<PosterGeneratorFactory> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="PosterGeneratorFactory"/> class.
        /// </summary>
        /// <param name="loggerFactory">Makes each generator's own logger.</param>
        /// <param name="designs">Holds the logo designs a text logo is drawn with, or <c>null</c> for plain ones.</param>
        public PosterGeneratorFactory(ILoggerFactory loggerFactory, PosterConfigurationService? designs = null)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

            _loggerFactory = loggerFactory;
            _logger = loggerFactory.CreateLogger<PosterGeneratorFactory>();
            LogoDesigns = designs == null ? null : designs.GetLogoDesign;
        }

        /// <summary>
        /// Gets or sets where a generator looks up a text logo's design. The demo images set it, since they draw with no
        /// server.
        /// </summary>
        public Func<Guid, LogoSettings>? LogoDesigns { get; set; }

        /// <summary>
        /// Gets one generator per offered style, so the configuration page can read each style's own description and
        /// shapes instead of keeping a copy.
        /// </summary>
        public static IReadOnlyList<IPosterGenerator> Catalog { get; } = PosterStyles.Offered
            .Select(style => (IPosterGenerator)MakerFor(style)(NullLoggerFactory.Instance))
            .ToArray();

        /// <summary>
        /// Makes the generator for a style, or Standard's when the style cannot lay out the shape.
        /// </summary>
        /// <param name="style">The design's style. One this version does not know draws as Standard.</param>
        /// <param name="shape">The shape being drawn.</param>
        /// <returns>A generator for one render at a time.</returns>
        public IPosterGenerator Create(PosterStyle style, ArtworkShape shape)
        {
            var generator = MakerFor(style)(_loggerFactory);
            if (!generator.Supports(shape))
            {
                _logger.LogWarning("Poster style {Style} does not support {Shape} posters; using Standard instead", style, shape);
                generator = MakerFor(PosterStyle.Standard)(_loggerFactory);
            }

            generator.LogoDesigns = LogoDesigns;
            return generator;
        }

        private static Func<ILoggerFactory, BasePosterGenerator> MakerFor(PosterStyle style)
            => Makers.TryGetValue(style, out var maker) ? maker : Makers[PosterStyle.Standard];

        private static Dictionary<PosterStyle, Func<ILoggerFactory, BasePosterGenerator>> Discover()
        {
            var makers = new Dictionary<PosterStyle, Func<ILoggerFactory, BasePosterGenerator>>();
            foreach (var type in typeof(BasePosterGenerator).Assembly.GetTypes())
            {
                if (type.IsAbstract || !typeof(BasePosterGenerator).IsAssignableFrom(type))
                {
                    continue;
                }

                // A generator takes the logger of its own type, which is all its constructor needs.
                var loggerType = typeof(Logger<>).MakeGenericType(type);
                var makeLogger = ActivatorUtilities.CreateFactory(loggerType, new[] { typeof(ILoggerFactory) });
                var make = ActivatorUtilities.CreateFactory(type, new[] { typeof(ILogger<>).MakeGenericType(type) });
                BasePosterGenerator Maker(ILoggerFactory loggers)
                    => (BasePosterGenerator)make(NoServices.Instance, new[] { makeLogger(NoServices.Instance, new object[] { loggers }) });

                makers[Maker(NullLoggerFactory.Instance).Style] = Maker;
            }

            return makers;
        }

        private sealed class NoServices : IServiceProvider
        {
            public static NoServices Instance { get; } = new();

            public object? GetService(Type serviceType) => null;
        }
    }
}
