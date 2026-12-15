using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MetadataMixer
{
    // The public SDK cannot pass a selected result between providers. All Nexus-specific
    // access is confined to a new, per-request instance, never the plugin or global API.
    internal static class NexusSelection
    {
        internal static string GetId(IEnumerable<Link> links)
        {
            if (links == null) return null;
            foreach (var link in links)
            {
                Uri uri;
                if (!Uri.TryCreate(link?.Url, UriKind.Absolute, out uri) ||
                    (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                    !string.Equals(uri.Host, "vndb.org", StringComparison.OrdinalIgnoreCase)) continue;
                var path = uri.AbsolutePath.Trim('/');
                if (Regex.IsMatch(path, @"\Av[1-9][0-9]*\z")) return path;
            }
            return null;
        }

        internal static void Select(OnDemandMetadataProvider provider, string id, CancellationToken token)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = provider.GetType();
            var search = type.GetMethod("GetVnSearchResultsAsync", flags, null,
                new[] { typeof(string), typeof(CancellationToken) }, null);
            var match = type.GetField("_matchedVisualNovel", flags);
            var complete = type.GetField("_dataSearchCompleted", flags);
            var idProperty = match?.FieldType.GetProperty("Id");
            if (type.FullName != "VNDBNexus.VNDBNexusMetadataProvider" || search == null ||
                !typeof(Task).IsAssignableFrom(search.ReturnType) || complete?.FieldType != typeof(bool) ||
                idProperty?.PropertyType != typeof(string) || match.IsInitOnly || complete.IsInitOnly)
                throw new NotSupportedException("VNDB Nexus 接口不兼容");

            token.ThrowIfCancellationRequested();
            // Avoid blocking the WPF synchronization context on an async HTTP continuation.
            var results = Task.Run(async () => {
                var task = (Task)search.Invoke(provider, new object[] { id, token });
                await task.ConfigureAwait(false);
                return task.GetType().GetProperty("Result")?.GetValue(task) as IEnumerable;
            }, token).GetAwaiter().GetResult();
            token.ThrowIfCancellationRequested();
            if (results != null)
            {
                foreach (var vn in results)
                {
                    if (vn == null || !match.FieldType.IsInstanceOfType(vn) ||
                        !string.Equals((string)idProperty.GetValue(vn), id, StringComparison.Ordinal)) continue;
                    match.SetValue(provider, vn);
                    complete.SetValue(provider, true);
                    return;
                }
            }
            // A name-only fallback could silently attach images from another release.
            throw new InvalidOperationException("VNDB Nexus 未返回同一编号");
        }
    }
}
