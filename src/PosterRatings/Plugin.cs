using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.PosterRatings;

public sealed class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public static Plugin? Instance { get; private set; }

    public Plugin(IApplicationPaths paths, IXmlSerializer serializer) : base(paths, serializer)
    {
        Instance = this;
    }

    public override string Name => "Poster Ratings";
    public override string Description => "Dynamic community-rating badges on movie and series posters. Original images are never modified.";
    public override Guid Id => new("c2729f4b-20ec-49ce-8726-13405598275a");

    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new PluginPageInfo
        {
            Name = "PosterRatings",
            EmbeddedResourcePath = "Jellyfin.Plugin.PosterRatings.Configuration.configPage.html"
        }
    ];
}

public sealed class PluginConfiguration : BasePluginConfiguration
{
    public bool Enabled { get; set; } = true;
    public bool Movies { get; set; } = true;
    public bool Series { get; set; } = true;
    public bool BottomLeft { get; set; }
}
