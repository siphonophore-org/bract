using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Bract.Models;

namespace Jellyfin.Plugin.Bract.Configuration
{
    /// <summary>
    /// Reads and saves the plugin's configuration for the services, so none of them reaches for the plugin itself.
    /// </summary>
    public class PluginConfigurationAccess
    {
        private static readonly PluginConfiguration Defaults = new();

        /// <summary>Gets the configuration in effect, or the defaults before the plugin has loaded.</summary>
        public virtual PluginConfiguration Current => Plugin.Instance?.Configuration ?? Defaults;

        /// <summary>Gets the server's frame extraction settings.</summary>
        public FrameExtractionSettings FrameExtraction => Current.FrameExtraction ?? Defaults.FrameExtraction;

        /// <summary>
        /// Saves a whole new configuration and rebuilds everything derived from it.
        /// </summary>
        /// <param name="configuration">The configuration to put in effect.</param>
        public virtual void Save(PluginConfiguration configuration) => Loaded().UpdateConfiguration(configuration);

        /// <summary>
        /// Saves the logo designs to their own file and rebuilds the lookups.
        /// </summary>
        /// <param name="logos">The designs to store. At least one is required.</param>
        public virtual void SaveLogoDesigns(IReadOnlyList<LogoConfiguration> logos) => Loaded().SaveLogoDesigns(logos);

        private static Plugin Loaded() => Plugin.Instance ?? throw new InvalidOperationException("The plugin has not loaded.");
    }
}
