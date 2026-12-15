using MetadataMixer;
using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using F = Playnite.SDK.Plugins.MetadataField;

// Run outside Playnite, with a private settings directory and no network requests.
class Host : RealProxy
{
    internal static readonly string Data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-" + Guid.NewGuid().ToString("N"));
    internal static readonly List<Plugin> Plugins = new List<Plugin>();
    internal static readonly List<string> Alerts = new List<string>();
    internal static Func<IMethodCallMessage,object> Dialog = null;
    public Host(Type type) : base(type) { }
    internal static T Make<T>() => (T)new Host(typeof(T)).GetTransparentProxy();
    public override IMessage Invoke(IMessage msg)
    {
        var call = (IMethodCallMessage)msg;
        try {
            object result;
            switch (call.MethodName)
            {
                case "get_Paths": result = Make<IPlaynitePathsAPI>(); break;
                case "get_Addons": result = Make<IAddons>(); break;
                case "get_ExtensionsDataPath": result = Data; break;
                case "get_Plugins": result = Plugins.ToList(); break;
                case "get_Dialogs": result = Make<IDialogsFactory>(); break;
                case "ShowMessage": Alerts.Add((string)call.Args[0]); result = MessageBoxResult.OK; break;
                default: if (Dialog == null) throw new NotSupportedException(call.MethodName); result = Dialog(call); break;
            }
            return new ReturnMessage(result, null, 0, call.LogicalCallContext, call);
        } catch (Exception e) { return new ReturnMessage(e, call); }
    }
    internal static IPlayniteAPI Init(string root)
    {
        var api = Make<IPlayniteAPI>();
        typeof(API).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] {api});
        var host = Assembly.LoadFrom(Path.Combine(root,"Playnite.dll"));
        var serializer = Activator.CreateInstance(host.GetType("Playnite.Common.DataSerializer"));
        typeof(Serialization).GetMethod("Init",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null, new[] {serializer});
        return api;
    }
}

class Source : MetadataPlugin
{
    readonly Guid id;
    public override Guid Id => id;
    public override string Name => "Test DB";
    public override List<F> SupportedFields { get; } = Enum.GetValues(typeof(F)).Cast<F>().ToList();
    public Source(Guid id, IPlayniteAPI api) : base(api) { this.id = id; }
    public Func<MetadataRequestOptions, OnDemandMetadataProvider> Build;
    public int Calls;
    public override OnDemandMetadataProvider GetMetadataProvider(MetadataRequestOptions options) { ++Calls; return Build(options); }
}
class Sample : OnDemandMetadataProvider
{
    public override List<F> AvailableFields { get; } = Enum.GetValues(typeof(F)).Cast<F>().ToList();
    public int LinkCalls, Disposed;
    public bool Cancel;
    public string Url = "https://vndb.org/v17";
    public override IEnumerable<Link> GetLinks(GetMetadataFieldArgs a) { ++LinkCalls; return Cancel ? null : new[] {new Link("VNDB", Url)}; }
    public override string GetName(GetMetadataFieldArgs a) => "Example";
    public override int? GetCommunityScore(GetMetadataFieldArgs a) => 83;
    public override string GetDescription(GetMetadataFieldArgs a) => "Summary";
    public override MetadataFile GetIcon(GetMetadataFieldArgs a) => new MetadataFile("file.png");
    public override IEnumerable<MetadataProperty> GetTags(GetMetadataFieldArgs a) => new List<MetadataProperty>();
    public override void Dispose() { ++Disposed; }
}

class TimedOutSample : Sample
{
    public override string GetName(GetMetadataFieldArgs a) => throw new AggregateException(new TaskCanceledException());
}

namespace VNDBNexus
{
    class VNDBNexusMetadataProvider : Sample
    {
        class VN { public string Id { get; set; } }
        VN _matchedVisualNovel = null;
        bool _dataSearchCompleted = false;
        internal int Searches;
        internal bool Wrong;
        async Task<List<VN>> GetVnSearchResultsAsync(string term, CancellationToken token)
        {
            ++Searches;
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            return new List<VN> { new VN {Id = "v170"}, new VN {Id = Wrong ? "v999" : term} };
        }
        public override MetadataFile GetCoverImage(GetMetadataFieldArgs a) => _dataSearchCompleted ? new MetadataFile(_matchedVisualNovel.Id + ".png") : null;
        public override MetadataFile GetBackgroundImage(GetMetadataFieldArgs a) => _dataSearchCompleted ? new MetadataFile(_matchedVisualNovel.Id + ".jpg") : null;
    }
}

class Tests
{
    static int count;
    static void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: " + name); Console.WriteLine("PASS " + (++count) + " " + name); }
    static IEnumerable<T> Children<T>(DependencyObject obj) where T:DependencyObject
    {
        if (obj is T) yield return (T)obj;
        foreach (object item in LogicalTreeHelper.GetChildren(obj))
            if (item is DependencyObject) foreach (var ch in Children<T>((DependencyObject)item)) yield return ch;
    }
    static void Render(UserControl control)
    {
        var root = new Border { Child = control, Background = Brushes.White };
        var s = new Size(480, 620);
        root.Measure(s); root.Arrange(new Rect(s)); root.UpdateLayout();
        var image = new RenderTargetBitmap(480,620,96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
        using (var f = File.Create(Path.Combine(Host.Data,"Settings.png"))) png.Save(f);
    }
    [STAThread] public static int Main(string[] argv)
    {
        try { Run(argv[0]); return 0; } catch (Exception ex) {Console.Error.WriteLine(ex); return 1;}
    }
    static void Run(string path)
    {
        var api = Host.Init(path);
        var mix = new MixerPlugin(api);
        var classic = new Source(new Guid("1da026f7-442d-4d13-a547-13c02a07de50"), api);
        classic.SupportedFields.Remove(F.Name);
        var nexus = new Source(new Guid("39229206-1199-4fee-a014-e8478ea4cd77"), api);
        var other = new Source(Guid.NewGuid(),api);
        var main = new Sample();
        var pictures = new VNDBNexus.VNDBNexusMetadataProvider();
        var optional = new Sample();
        classic.Build = x => main;
        nexus.Build = x => pictures;
        other.Build = x => optional;
        Host.Plugins.AddRange(new Plugin[] { mix, classic, nexus, other });
        var a = new GetMetadataFieldArgs();
        var game = new Game("Fixture");
        var request = new MetadataRequestOptions(game,false);
        var settings = mix.GetSettings(false);
        settings.BeginEdit();
        var view = mix.GetSettingsView(false);
        Render(view);
        var boxes = Children<ComboBox>(view).ToArray();
        Check(boxes.Length == 19 && mix.SupportedFields.Count == 19, "19 controls and routes");
        Check((Guid)boxes[0].SelectedValue == nexus.Id && (Guid)boxes[1].SelectedValue == nexus.Id && (Guid)boxes[2].SelectedValue == Guid.Empty && (Guid)boxes[3].SelectedValue == classic.Id, "image and metadata defaults");
        Check(boxes[0].Items.Count == 4, "no self in choices");
        boxes[2].SelectedValue = other.Id;
        settings.CancelEdit();
        using (var p = mix.GetMetadataProvider(request))
        {
            Check(p.AvailableFields.Count == 11 && p.GetIcon(a) == null && classic.Calls == 0, "lazy init, skipped icon and cancelled settings");
            Check(p.GetCoverImage(a)?.Path == "v17.png" && p.GetBackgroundImage(a)?.Path == "v17.jpg", "images-first ID pairing; ignore mismatches");
            Check(p.GetName(a) == "Example" && p.GetCommunityScore(a) == 83 && p.GetCommunityScore(a) == 83 && p.GetTags(a) == null, "name, numeric cache and empty collection");
            Check(p.GetLinks(a).Count() == 1 && main.LinkCalls == 1 && pictures.Searches == 1 && classic.Calls == 1 && nexus.Calls == 1, "one picker and one lookup per game");
            Check(game.Name == "Fixture", "original game unchanged");
        }
        Check(main.Disposed == 1 && pictures.Disposed == 1 && Host.Alerts.Count == 0, "provider lifetime");
        pictures.Wrong = true;
        using (var p = mix.GetMetadataProvider(request))
            Check(p.GetName(a) == "Example" && p.GetCoverImage(a) == null && p.GetBackgroundImage(a) == null, "wrong ID cannot attach images");
        Check(Host.Alerts.Count == 1, "one warning per request");
        pictures.Wrong = false;
        int calls = nexus.Calls;
        main.Cancel = true;
        using (var p = mix.GetMetadataProvider(request))
            Check(p.GetLinks(a) == null && p.GetCoverImage(a) == null && nexus.Calls == calls, "cancel first picker stops pair");
        main.Cancel = false;
        using (var p = mix.GetMetadataProvider(new MetadataRequestOptions(game, true)))
            Check(!p.AvailableFields.Contains(F.Name) && p.GetName(a) == null && p.AvailableFields.Count == 2, "background skips interactive provider");
        settings.BeginEdit();
        var edit = mix.GetSettingsView(false);
        boxes = Children<ComboBox>(edit).ToArray();
        var buttons = Children<Button>(edit).ToArray();
        buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        List<string> errors;
        Check(!settings.VerifySettings(out errors), "prevent empty default");
        buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        boxes[2].SelectedValue = other.Id;
        boxes[11].SelectedValue = Guid.Empty;
        Check(settings.VerifySettings(out errors), "restore VNDB preset and change icon/links");
        settings.EndEdit();
        var saved = new MixerPlugin(api);
        using (var p = saved.GetMetadataProvider(request))
        {
            Check(p.GetIcon(a)?.Path == "file.png" && p.GetLinks(a) == null, "persisted alternate source and skipped links");
            Check(p.GetCoverImage(a)?.Path == "v17.png", "link sharing even if Links are skipped");
        }
        // A provider's own cancellation must not stop an unrelated source or prompt again.
        int alerts = Host.Alerts.Count;
        int nexusCalls = nexus.Calls;
        classic.Build = x => { throw new TaskCanceledException(); };
        using (var p = saved.GetMetadataProvider(request))
        {
            Check(p.GetName(a) == null && p.GetCoverImage(a) == null && nexus.Calls == nexusCalls &&
                p.GetIcon(a)?.Path == "file.png", "provider startup timeout skips only the failed source and its dependent lookup");
        }
        Check(Host.Alerts.Count == alerts + 1, "provider timeout shows one warning");
        classic.Build = x => new TimedOutSample();
        using (var p = saved.GetMetadataProvider(request))
            Check(p.GetName(a) == null && p.GetDescription(a) == null && p.GetIcon(a)?.Path == "file.png" &&
                p.GetCoverImage(a)?.Path == "v17.png", "wrapped field timeout preserves independent data and a verified VNDB ID");
        using (var stop = new CancellationTokenSource())
        {
            var during = new GetMetadataFieldArgs();
            typeof(GetMetadataFieldArgs).GetProperty("CancelToken").GetSetMethod(true).Invoke(during, new object[] {stop.Token});
            alerts = Host.Alerts.Count;
            classic.Build = x => { stop.Cancel(); throw new OperationCanceledException(stop.Token); };
            using (var p = saved.GetMetadataProvider(request))
            {
                p.GetName(during);
                Check(p.GetIcon(a) == null, "host cancellation stops independent providers too");
            }
            Check(Host.Alerts.Count == alerts, "host cancellation is silent");
        }
        classic.Build = x => main;
        Host.Plugins.Remove(other);
        using (var p = saved.GetMetadataProvider(request))
            Check(p.GetIcon(a) == null && p.GetName(a) == "Example", "missing plugin isolated");
        var canceled = new GetMetadataFieldArgs();
        typeof(GetMetadataFieldArgs).GetProperty("CancelToken").GetSetMethod(true).Invoke(canceled, new object[] {new CancellationToken(true)});
        using (var p = saved.GetMetadataProvider(request)) Check(p.GetName(canceled) == null, "cancel token");
        main.Url = "https://vndb.org.example/v17";
        using (var p = mix.GetMetadataProvider(request))
            Check(p.GetName(a) == "Example" && p.GetCoverImage(a) == null, "foreign link cannot provide a VNDB ID");
        main.Url = "https://vndb.org/v17";
        var perGame = saved.GetSettings(false);
        var panel = saved.GetSettingsView(false);
        perGame.BeginEdit();
        Children<CheckBox>(panel).Single().IsChecked = true;
        perGame.EndEdit();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        bool cancel = false;
        Host.Dialog = call => {
            if (call.MethodName == "GetCurrentAppWindow") return null;
            if (call.MethodName != "CreateWindow") throw new NotSupportedException(call.MethodName);
            var window = new Window { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
            window.Loaded += (s,e) => {
                var toggles = Children<ComboBox>(window).ToArray();
                toggles[3].SelectedValue = Guid.Empty;
                Children<Button>(window).First(b => cancel ? b.IsCancel : b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            return window;
        };
        using (var p = saved.GetMetadataProvider(request))
            Check(p.GetName(a) == null && p.GetCoverImage(a)?.Path == "v17.png", "one-time override");
        Check(saved.LoadPluginSettings<RouteConfig>().Sources["Name"] == classic.Id, "temporary choice did not change saved settings");
        cancel = true;
        Check(saved.GetMetadataProvider(request) == null, "dismiss temporary dialog without querying");
        using (var p = saved.GetMetadataProvider(new MetadataRequestOptions(game,true)))
            Check(p != null, "no optional dialog in background");
        app.Shutdown();
        Console.WriteLine("Isolated test output: " + Host.Data);
    }
}
