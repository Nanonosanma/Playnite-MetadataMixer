using Playnite.SDK;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using F = Playnite.SDK.Plugins.MetadataField;

[assembly: AssemblyTitle("Metadata Mixer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.6.2")]

namespace MetadataMixer
{
    public sealed class RouteConfig
    {
        public Dictionary<string, Guid> Sources { get; set; } = new Dictionary<string, Guid>();
        public bool AskBeforeDownload { get; set; }

        internal static Guid DefaultFor(F field)
        {
            switch (field)
            {
                case F.BackgroundImage: case F.CoverImage: return SourcesCatalog.Nexus;
                case F.Name: case F.Genres: case F.ReleaseDate: case F.Developers:
                case F.Publishers: case F.Tags: case F.Description: case F.Links:
                case F.CommunityScore: return SourcesCatalog.Classic;
                default: return Guid.Empty;
            }
        }

        internal Guid Get(F field)
        {
            Guid id;
            return Sources != null && Sources.TryGetValue(field.ToString(), out id) ? id : DefaultFor(field);
        }

        internal RouteConfig Copy()
        {
            return new RouteConfig {
                AskBeforeDownload = AskBeforeDownload,
                Sources = MixerPlugin.Fields.ToDictionary(f => f.ToString(), Get)
            };
        }
    }

    internal static class SourcesCatalog
    {
        internal static readonly Guid Classic = new Guid("1da026f7-442d-4d13-a547-13c02a07de50");
        internal static readonly Guid Nexus = new Guid("39229206-1199-4fee-a014-e8478ea4cd77");

        internal static string Label(Guid id, MetadataPlugin plugin = null)
        {
            if (id == Guid.Empty) return "跳过（保留原值）";
            if (id == Classic) return "PlayniteVndb";
            if (id == Nexus) return "VNDB Nexus";
            return plugin == null ? id.ToString("N").Substring(0, 8) : plugin.Name;
        }

        internal static bool Supports(MetadataPlugin source, F field)
        {
            // PlayniteVndb 2.2.2 returns Name despite not advertising it, and has no critic getter.
            if (source.Id == Classic && field == F.Name) return true;
            if (source.Id == Classic && field == F.CriticScore) return false;
            return source.SupportedFields != null && source.SupportedFields.Contains(field);
        }
    }

    public sealed class MixerPlugin : MetadataPlugin
    {
        internal static readonly Guid PluginId = new Guid("9ca7c288-7378-4d89-ac66-c6c8aa38a9c9");
        internal static readonly List<F> Fields = Enum.GetValues(typeof(F)).Cast<F>().ToList();
        internal static readonly ILogger Log = LogManager.GetLogger();
        private readonly SettingsSession settings;
        public override Guid Id => PluginId;
        public override string Name => "资料数据组合器";
        public override List<F> SupportedFields => new List<F>(Fields);

        public MixerPlugin(IPlayniteAPI api) : base(api)
        {
            Properties = new MetadataPluginProperties { HasSettings = true };
            RouteConfig config = null;
            try { config = LoadPluginSettings<RouteConfig>(); }
            catch (Exception e) { Log.Warn("[MetadataMixer] 读取设置失败，使用默认值：" + e.GetType().Name); }
            settings = new SettingsSession(this, config ?? new RouteConfig());
        }

        // Resolve after all add-ons have finished loading; never instantiate another copy of a plugin.
        private Dictionary<Guid, MetadataPlugin> Sources()
        {
            return PlayniteApi.Addons.Plugins.OfType<MetadataPlugin>()
                .Where(p => p.Id != PluginId && p.Id != Guid.Empty)
                .GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        }

        public override ISettings GetSettings(bool firstRunSettings) => settings;
        public override UserControl GetSettingsView(bool firstRunSettings)
        {
            settings.BeginEdit();
            return new RouteEditor(settings.Draft, Sources(), false);
        }

        public override OnDemandMetadataProvider GetMetadataProvider(MetadataRequestOptions options)
        {
            var config = settings.Current.Copy();
            var sources = Sources();
            if (!options.IsBackgroundDownload && config.AskBeforeDownload &&
                !RouteEditor.Ask(PlayniteApi, config, sources, options.GameData.Name))
                return null;
            return new MixedProvider(options, config, sources, text => PlayniteApi.Dialogs.ShowMessage(text, Name));
        }
    }

    internal sealed class SettingsSession : ISettings
    {
        private readonly MixerPlugin plugin;
        internal RouteConfig Current { get; private set; }
        internal RouteConfig Draft { get; private set; }

        public SettingsSession(MixerPlugin plugin, RouteConfig current)
        {
            this.plugin = plugin;
            Current = current;
        }

        public void BeginEdit() { if (Draft == null) Draft = Current.Copy(); }
        public void CancelEdit() { Draft = null; }
        public void EndEdit()
        {
            if (Draft == null) return;
            plugin.SavePluginSettings(Draft);
            Current = Draft.Copy();
            Draft = null;
        }
        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            if (Draft != null && !Draft.AskBeforeDownload && MixerPlugin.Fields.All(f => Draft.Get(f) == Guid.Empty))
                errors.Add("请至少选择一个字段的资料来源，或启用下载前调整。");
            return errors.Count == 0;
        }
    }
}
