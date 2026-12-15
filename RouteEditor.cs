using Playnite.SDK;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using F = Playnite.SDK.Plugins.MetadataField;

namespace MetadataMixer
{
    internal sealed class RouteEditor : UserControl
    {
        private readonly RouteConfig draft;
        private readonly Dictionary<Guid, MetadataPlugin> sources;
        private readonly Dictionary<F, ComboBox> boxes = new Dictionary<F, ComboBox>();
        private readonly StackPanel rows = new StackPanel { Margin = new Thickness(0, 0, 10, 4) };
        private readonly TextBlock summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };

        private sealed class Choice
        {
            public Guid Id { get; set; }
            public string Title { get; set; }
            public override string ToString() => Title;
        }

        private static Button ButtonFor(string text, Action act)
        {
            var button = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 2, 8, 2) };
            button.Click += (s, e) => act();
            return button;
        }

        internal RouteEditor(RouteConfig config, Dictionary<Guid, MetadataPlugin> sources, bool single)
        {
            draft = config;
            this.sources = sources;
            var root = new DockPanel { Margin = new Thickness(8, 4, 8, 4), LastChildFill = true };
            Content = root;
            var top = new StackPanel();
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            top.Children.Add(new TextBlock {
                Text = single ? "本次下载的字段来源" : "按字段选择资料来源",
                FontWeight = FontWeights.SemiBold, FontSize = 17, Margin = new Thickness(0, 2, 0, 5)
            });
            top.Children.Add(new TextBlock {
                Text = single ? "只对本次下载生效，不会更改默认设置。" :
                    "手动下载时选择「资料数据组合器」。两个 VNDB 插件按同一编号取数，其他来源可能需要另选游戏。",
                TextWrapping = TextWrapping.Wrap, Opacity = 0.85, Margin = new Thickness(0, 0, 0, 8)
            });
            if (!single)
            {
                var ask = new CheckBox { Content = "每次手动下载前，允许临时调整来源", IsChecked = draft.AskBeforeDownload,
                    Margin = new Thickness(0, 2, 0, 8) };
                ask.Checked += (s, e) => draft.AskBeforeDownload = true;
                ask.Unchecked += (s, e) => draft.AskBeforeDownload = false;
                top.Children.Add(ask);
            }
            var actions = new WrapPanel();
            actions.Children.Add(ButtonFor("恢复 VNDB 默认", () => SetAll(RouteConfig.DefaultFor)));
            actions.Children.Add(ButtonFor("全部跳过", () => SetAll(f => Guid.Empty)));
            top.Children.Add(actions);
            summary.Margin = new Thickness(0, 6, 0, 4);
            top.Children.Add(summary);
            root.Children.Add(new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 610, VerticalAlignment = VerticalAlignment.Top });

            Group("图像");
            Add(F.CoverImage, "封面图像"); Add(F.BackgroundImage, "背景图像"); Add(F.Icon, "图标");
            Group("基本资料");
            Add(F.Name, "游戏名称"); Add(F.Description, "描述"); Add(F.Genres, "类型");
            Add(F.Developers, "开发商"); Add(F.Publishers, "发行商"); Add(F.ReleaseDate, "发售日期");
            Add(F.Tags, "标签"); Add(F.CommunityScore, "社区评分"); Add(F.Links, "相关链接");
            Group("其他资料");
            Add(F.Platform, "平台"); Add(F.Series, "系列"); Add(F.CriticScore, "媒体评分");
            Add(F.Features, "功能"); Add(F.AgeRating, "年龄分级"); Add(F.Region, "地区"); Add(F.InstallSize, "安装大小");
            UpdateSummary();
        }

        private void Group(string label)
        {
            rows.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold,
                FontSize = 15, Margin = new Thickness(0, 10, 0, 4) });
        }

        private void Add(F field, string label)
        {
            var choices = new List<Choice> { new Choice { Title = SourcesCatalog.Label(Guid.Empty) } };
            foreach (var source in sources.Values.OrderBy(p => SourcesCatalog.Label(p.Id, p)))
            {
                if (SourcesCatalog.Supports(source, field))
                    choices.Add(new Choice { Id = source.Id, Title = SourcesCatalog.Label(source.Id, source) });
            }
            foreach (var id in new[] { draft.Get(field), RouteConfig.DefaultFor(field) })
            {
                if (!choices.Any(c => c.Id == id))
                    choices.Add(new Choice { Id = id, Title = SourcesCatalog.Label(id) + "（不可用）" });
            }
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var caption = new TextBlock { Text = label, Width = 92, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(caption);
            var box = new ComboBox { ItemsSource = choices, SelectedValuePath = "Id", DisplayMemberPath = "Title",
                SelectedValue = draft.Get(field), MinHeight = 29, VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = label + "的资料来源" };
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            box.SelectionChanged += (s, e) => {
                if (e.AddedItems.Count == 1 && e.AddedItems[0] is Choice)
                {
                    draft.Sources[field.ToString()] = ((Choice)e.AddedItems[0]).Id;
                    UpdateSummary();
                }
            };
            boxes.Add(field, box);
            row.Children.Add(box);
            rows.Children.Add(row);
        }

        private void SetAll(Func<F, Guid> pick)
        {
            foreach (var pair in boxes) pair.Value.SelectedValue = pick(pair.Key);
        }

        private void UpdateSummary()
        {
            int count = 0, missing = 0;
            foreach (var field in MixerPlugin.Fields)
            {
                var id = draft.Get(field);
                if (id == Guid.Empty) continue;
                MetadataPlugin source;
                if (sources.TryGetValue(id, out source) && SourcesCatalog.Supports(source, field)) ++count;
                else ++missing;
            }
            summary.Text = "已启用 " + count + " / " + MixerPlugin.Fields.Count + " 个字段" +
                (missing == 0 ? "　·　未返回的数据保留原值" : "　·　" + missing + " 个字段的来源不可用，请检查插件是否启用");
        }

        internal static bool Ask(IPlayniteAPI api, RouteConfig draft, Dictionary<Guid, MetadataPlugin> sources, string name)
        {
            return Application.Current.Dispatcher.Invoke(() => {
                var window = api.Dialogs.CreateWindow(new WindowCreationOptions { ShowCloseButton = true, ShowMinimizeButton = false });
                window.Title = "资料数据组合器 — " + name;
                var owner = api.Dialogs.GetCurrentAppWindow();
                if (owner != null && owner != window && owner.IsVisible) window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                window.Width = Math.Min(550, SystemParameters.WorkArea.Width * 0.9);
                window.Height = Math.Min(730, SystemParameters.WorkArea.Height * 0.9);
                window.MinWidth = Math.Min(370, window.Width);
                window.MinHeight = Math.Min(410, window.Height);
                var content = new DockPanel { Margin = new Thickness(12) };
                var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 10, 0, 0) };
                var ok = ButtonFor("开始下载", () => {
                    if (MixerPlugin.Fields.All(f => draft.Get(f) == Guid.Empty))
                        api.Dialogs.ShowMessage("请至少选择一个字段的资料来源。", "资料数据组合器");
                    else window.DialogResult = true;
                });
                var cancel = ButtonFor("取消", () => window.DialogResult = false);
                ok.IsDefault = true;
                cancel.IsCancel = true;
                footer.Children.Add(ok);
                footer.Children.Add(cancel);
                DockPanel.SetDock(footer, Dock.Bottom);
                content.Children.Add(footer);
                content.Children.Add(new RouteEditor(draft, sources, true));
                window.Content = content;
                return window.ShowDialog() == true;
            });
        }
    }
}
