using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Microsoft.Extensions.Logging;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Services.Artwork
{
    /// <summary>
    /// The stored shape of the logo design file.
    /// </summary>
    public class LogoDesignDocument
    {
        /// <summary>Gets or sets the stored logo designs.</summary>
        [SuppressMessage("Design", "CA1002:Do not expose generic lists", Justification = "List<T> is the shape the JSON store round-trips")]
        [SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Setter required for JSON deserialization")]
        public List<LogoConfiguration> Logos { get; set; } = new List<LogoConfiguration>();
    }

    /// <summary>
    /// Keeps the logo designs in their own JSON file beside the plugin's configuration instead of
    /// inside it, so editing a logo never rewrites the whole configuration and the designs can grow
    /// without bloating the XML the server reads on every start.
    /// </summary>
    /// <remarks>
    /// Kept through the shared <see cref="JsonFileStore{T}"/>, which moves a file it could not read aside before anything
    /// is written over it. The parameterless constructor keeps everything in memory, for tests and for any caller with no
    /// data directory to write to.
    /// </remarks>
    public sealed class LogoDesignStore
    {
        private readonly JsonFileStore<LogoDesignDocument>? _file;
        private List<LogoConfiguration> _memory = new List<LogoConfiguration>();

        /// <summary>
        /// Initializes a new instance of the <see cref="LogoDesignStore"/> class backed by a file.
        /// </summary>
        /// <param name="path">Absolute path to the JSON file holding the designs.</param>
        /// <param name="logger">Reports a file that cannot be read.</param>
        public LogoDesignStore(string path, ILogger<LogoDesignStore>? logger = null)
        {
            _file = new JsonFileStore<LogoDesignDocument>(path, logger);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="LogoDesignStore"/> class that keeps the
        /// designs in memory only.
        /// </summary>
        public LogoDesignStore()
        {
        }

        /// <summary>Returns the stored designs, or an empty list when there are none or the file cannot be read.</summary>
        public IReadOnlyList<LogoConfiguration> Load()
        {
            return TryLoad(out var logos) ? logos : Array.Empty<LogoConfiguration>();
        }

        /// <summary>
        /// Reads the stored designs. Returns false when the file exists but cannot be read, so the
        /// caller can tell a damaged file, which must be left alone, from a first run with no file.
        /// </summary>
        /// <param name="logos">The stored designs; empty when there are none or the file cannot be read.</param>
        public bool TryLoad(out IReadOnlyList<LogoConfiguration> logos)
        {
            if (_file == null)
            {
                logos = _memory.ToList();
                return true;
            }

            var readable = _file.TryLoad(out var document);
            logos = document.Logos?.Where(logo => logo != null).ToList() ?? new List<LogoConfiguration>();
            return readable;
        }

        /// <summary>Replaces the stored designs.</summary>
        /// <param name="logos">The designs to store.</param>
        public void Save(IEnumerable<LogoConfiguration> logos)
        {
            ArgumentNullException.ThrowIfNull(logos);

            var list = logos.ToList();
            if (_file == null)
            {
                _memory = list;
                return;
            }

            _file.Save(new LogoDesignDocument { Logos = list });
        }
    }
}
