using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using F = Playnite.SDK.Plugins.MetadataField;

namespace MetadataMixer
{
    internal sealed class MixedProvider : OnDemandMetadataProvider
    {
        private readonly MetadataRequestOptions options;
        private readonly Dictionary<Guid, MetadataPlugin> sources;
        private readonly Dictionary<F, Guid> routes = new Dictionary<F, Guid>();
        private readonly Dictionary<Guid, OnDemandMetadataProvider> opened = new Dictionary<Guid, OnDemandMetadataProvider>();
        private readonly Dictionary<F, object> cache = new Dictionary<F, object>();
        private readonly HashSet<Guid> timedOut = new HashSet<Guid>();
        private readonly HashSet<string> warnings = new HashSet<string>();
        private readonly Action<string> notify;
        private readonly object sync = new object();
        private bool disposed, canceled;
        private readonly bool paired;
        private string vndbId;

        public MixedProvider(MetadataRequestOptions options, RouteConfig config,
            Dictionary<Guid, MetadataPlugin> sources, Action<string> notify)
        {
            this.options = options;
            this.sources = sources;
            this.notify = notify;
            foreach (var field in MixerPlugin.Fields)
            {
                var id = config.Get(field);
                if (id == Guid.Empty || id == MixerPlugin.PluginId) continue;
                // This version of PlayniteVndb only supports interactive selection.
                if (id == SourcesCatalog.Classic && options.IsBackgroundDownload) continue;
                MetadataPlugin source;
                if (!sources.TryGetValue(id, out source) || !SourcesCatalog.Supports(source, field))
                {
                    warnings.Add(SourcesCatalog.Label(id, source) + " 不可用，已跳过对应字段。请检查插件和字段设置。");
                    continue;
                }
                routes[field] = id;
            }
            paired = routes.ContainsValue(SourcesCatalog.Classic) && routes.ContainsValue(SourcesCatalog.Nexus);
        }

        public override List<F> AvailableFields => routes.Keys.ToList();

        private OnDemandMetadataProvider Open(Guid id, GetMetadataFieldArgs args)
        {
            OnDemandMetadataProvider provider;
            if (opened.TryGetValue(id, out provider)) return provider;
            opened.Add(id, null); // A failed or cancelled search must not prompt again on each field.
            var source = sources[id];
            try
            {
                if (paired && id == SourcesCatalog.Nexus)
                {
                    if (Open(SourcesCatalog.Classic, args) == null || canceled || vndbId == null) return null;
                }
                args.CancelToken.ThrowIfCancellationRequested();
                var game = options.GameData.GetCopy();
                if (id == SourcesCatalog.Classic && Regex.IsMatch(game.Name ?? "", @"\Av[1-9][0-9]*\z"))
                    game.Name = "id:" + game.Name;
                if (paired && id == SourcesCatalog.Nexus) game.Name = vndbId;
                provider = source.GetMetadataProvider(new MetadataRequestOptions(game, options.IsBackgroundDownload));
                if (provider == null) return null;
                if (paired && id == SourcesCatalog.Classic)
                {
                    // PlayniteVndb performs the search on its first AvailableFields access.
                    if (provider.AvailableFields?.Count == 0) canceled = true;
                    else
                    {
                        // The selection is still useful if the plugin fails to format external links.
                        IEnumerable<Link> links = null;
                        try
                        {
                            links = NonEmpty(provider.GetLinks(args));
                            if (links == null) canceled = true;
                            vndbId = NexusSelection.GetId(links);
                        }
                        catch (Exception error) { Report(source, "Links", error, args); }
                        if (routes.ContainsKey(F.Links) && routes[F.Links] == id) cache[F.Links] = links;
                        if (vndbId == null && !canceled)
                            warnings.Add("未能确认 VNDB 编号，已跳过 VNDB Nexus，避免匹配到其他作品。");
                    }
                }
                if (paired && id == SourcesCatalog.Nexus)
                    NexusSelection.Select(provider, vndbId, args.CancelToken);
                opened[id] = provider;
                return provider;
            }
            catch (Exception e)
            {
                Report(source, "初始化", e, args);
                if (paired && id == SourcesCatalog.Classic)
                    warnings.Add("未获得 VNDB 编号，本次不会自动匹配 VNDB Nexus。可在组合器中单独选择 VNDB Nexus。");
            }
            if (provider != null) Close(provider);
            return null;
        }

        private void Report(MetadataPlugin source, string stage, Exception error, GetMetadataFieldArgs args)
        {
            // A provider may cancel its own HTTP request on timeout. Only the host token cancels the entire download.
            if (args.CancelToken.IsCancellationRequested) { canceled = true; return; }
            var cause = error.GetBaseException();
            string label = SourcesCatalog.Label(source.Id, source);
            MixerPlugin.Log.Warn("[MetadataMixer] " + label + " / " + stage + " / " + cause.GetType().Name);
            if (cause is OperationCanceledException || cause is TimeoutException || error is OperationCanceledException)
            {
                timedOut.Add(source.Id);
                warnings.Add(label + " 请求超时或被该来源取消，已跳过该来源的剩余字段。");
            }
            else if (paired && source.Id == SourcesCatalog.Nexus && stage == "初始化")
                warnings.Add("VNDB Nexus 按编号联动失败，已跳过该来源。请检查网络和插件版本，或将其设为唯一的 VNDB 来源。");
            else warnings.Add(label + " 获取部分资料失败，已保留原值。请检查网络和该插件的设置。");
        }

        private T Read<T>(F field, GetMetadataFieldArgs args, Func<OnDemandMetadataProvider, T> read)
        {
            lock (sync)
            {
                Guid id;
                if (args.CancelToken.IsCancellationRequested) canceled = true;
                if (disposed || canceled || !routes.TryGetValue(field, out id))
                    return default(T);
                object cached;
                if (cache.TryGetValue(field, out cached)) return cached == null ? default(T) : (T)cached;
                var provider = Open(id, args);
                if (provider == null || canceled || timedOut.Contains(id) || args.CancelToken.IsCancellationRequested) return default(T);
                // Opening PlayniteVndb may already have populated Links for the shared selection.
                if (cache.TryGetValue(field, out cached)) return cached == null ? default(T) : (T)cached;
                T value = default(T);
                try
                {
                    var available = provider.AvailableFields;
                    if (available == null || available.Contains(field)) value = read(provider);
                }
                catch (Exception e) { Report(sources[id], field.ToString(), e, args); }
                cache[field] = value;
                return value;
            }
        }

        private static IEnumerable<T> NonEmpty<T>(IEnumerable<T> items) where T : class
        {
            var list = items?.Where(x => x != null).ToList();
            return list != null && list.Count > 0 ? list : null;
        }

        private static string Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
        public override string GetName(GetMetadataFieldArgs a) => Read(F.Name, a, p => Text(p.GetName(a)));
        public override string GetDescription(GetMetadataFieldArgs a) => Read(F.Description, a, p => Text(p.GetDescription(a)));
        public override ReleaseDate? GetReleaseDate(GetMetadataFieldArgs a) => Read(F.ReleaseDate, a, p => p.GetReleaseDate(a));
        public override int? GetCriticScore(GetMetadataFieldArgs a) => Read(F.CriticScore, a, p => p.GetCriticScore(a));
        public override int? GetCommunityScore(GetMetadataFieldArgs a) => Read(F.CommunityScore, a, p => p.GetCommunityScore(a));
        public override ulong? GetInstallSize(GetMetadataFieldArgs a) => Read(F.InstallSize, a, p => p.GetInstallSize(a));
        public override MetadataFile GetCoverImage(GetMetadataFieldArgs a) => Read(F.CoverImage, a, p => p.GetCoverImage(a));
        public override MetadataFile GetBackgroundImage(GetMetadataFieldArgs a) => Read(F.BackgroundImage, a, p => p.GetBackgroundImage(a));
        public override MetadataFile GetIcon(GetMetadataFieldArgs a) => Read(F.Icon, a, p => p.GetIcon(a));
        public override IEnumerable<Link> GetLinks(GetMetadataFieldArgs a) => Read(F.Links, a, p => NonEmpty(p.GetLinks(a)));
        public override IEnumerable<MetadataProperty> GetGenres(GetMetadataFieldArgs a) => Read(F.Genres, a, p => NonEmpty(p.GetGenres(a)));
        public override IEnumerable<MetadataProperty> GetDevelopers(GetMetadataFieldArgs a) => Read(F.Developers, a, p => NonEmpty(p.GetDevelopers(a)));
        public override IEnumerable<MetadataProperty> GetPublishers(GetMetadataFieldArgs a) => Read(F.Publishers, a, p => NonEmpty(p.GetPublishers(a)));
        public override IEnumerable<MetadataProperty> GetTags(GetMetadataFieldArgs a) => Read(F.Tags, a, p => NonEmpty(p.GetTags(a)));
        public override IEnumerable<MetadataProperty> GetFeatures(GetMetadataFieldArgs a) => Read(F.Features, a, p => NonEmpty(p.GetFeatures(a)));
        public override IEnumerable<MetadataProperty> GetAgeRatings(GetMetadataFieldArgs a) => Read(F.AgeRating, a, p => NonEmpty(p.GetAgeRatings(a)));
        public override IEnumerable<MetadataProperty> GetSeries(GetMetadataFieldArgs a) => Read(F.Series, a, p => NonEmpty(p.GetSeries(a)));
        public override IEnumerable<MetadataProperty> GetRegions(GetMetadataFieldArgs a) => Read(F.Region, a, p => NonEmpty(p.GetRegions(a)));
        public override IEnumerable<MetadataProperty> GetPlatforms(GetMetadataFieldArgs a) => Read(F.Platform, a, p => NonEmpty(p.GetPlatforms(a)));

        private static void Close(OnDemandMetadataProvider provider)
        {
            try { provider.Dispose(); }
            catch (Exception e) { MixerPlugin.Log.Warn("[MetadataMixer] 释放来源失败：" + e.GetType().Name); }
        }

        public override void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                foreach (var provider in opened.Values.Where(p => p != null)) Close(provider);
                opened.Clear();
                cache.Clear();
            }
            if (!canceled && !options.IsBackgroundDownload && warnings.Count > 0)
                notify(string.Join(Environment.NewLine, warnings));
        }
    }
}
