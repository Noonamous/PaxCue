using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow {
 internal sealed partial class WallEditor {
  // Keep the whole-song canvas available for arrangement. In the closer view,
  // show the selected slide at full quality with its neighbours in a filmstrip.
  readonly ListBox film = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent };
  readonly HashSet<FilmCell> visibleCells = [];
  readonly ContentControl inspection = new() {
   Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch,
   VerticalContentAlignment = VerticalAlignment.Stretch
  };
  readonly List<(Button Button, TextBlock Label)> insertTools = [];
  readonly Grid work = new();
  readonly TextBlock liveNotice = Ui.Words("Live", 12, Ui.Live, true);
  Button? duplicateSlide;
  bool followingSelection, fitted;
  Guid? onScreen;
  FilmEntry[] filmRows = [];

  sealed record FilmEntry(WallEditor Owner, Guid Id, int Number, string Group, string Name, string? Color) {
   public override string ToString() => $"{Number}   {Name}";
  }

  // Only realised rows create preview surfaces. No image snapshots, thumbnail
  // files or live-output elements are shared with the editor.
  sealed class FilmCell : StackPanel {
   readonly Surface preview = new() { IsHitTestVisible = false };
   readonly TextBlock number = Ui.Words("", 12, Ui.Soft);
   readonly Border groupColor = new() {
    Width = 10, Height = 10, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 6, 0)
   };
   readonly TextBlock title = Ui.Words("", 13, Ui.Text, true);
   readonly TextBlock group = Ui.Words("", 14, Ui.Text, true);
   readonly TextBlock live = Ui.Words("Live", 12, Ui.Live, true);
   readonly Border frame = new() {
    CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2),
    Padding = new Thickness(2), BorderBrush = Brushes.Transparent
   };
   FilmEntry? item;
   Scene? scene, behind;

   public FilmCell() {
    Background = Brushes.Transparent;
    Cursor = Cursors.Hand;
    Margin = new Thickness(0, 0, 6, 8);
    group.Margin = new Thickness(5, 7, 0, 5);
    Children.Add(group);
    frame.Child = new DesignPreview(preview);
    Children.Add(frame);
    var description = new DockPanel { Margin = new Thickness(4, 3, 4, 0) };
    DockPanel.SetDock(groupColor, Dock.Left);
    description.Children.Add(groupColor);
    DockPanel.SetDock(number, Dock.Left);
    number.Margin = new Thickness(0, 0, 8, 0);
    description.Children.Add(number);
    DockPanel.SetDock(live, Dock.Right);
    live.Margin = new Thickness(5, 0, 0, 0);
    description.Children.Add(live);
    description.Children.Add(title);
    Children.Add(description);
    DataContextChanged += (_, _) => Connect(IsLoaded ? DataContext as FilmEntry : null);
    Loaded += (_, _) => Connect(DataContext as FilmEntry);
    Unloaded += (_, _) => Connect(null);
    MouseEnter += (_, _) => Paint();
    MouseLeave += (_, _) => Paint();
   }

   void Connect(FilmEntry? next) {
    item?.Owner.visibleCells.Remove(this);
    item = next;
    if (item is null) {
     preview.StopRenderingTimers();
     scene = behind = null;
     return;
    }
    item.Owner.visibleCells.Add(this);
    title.Text = item.Name;
    groupColor.Background = ToneOr(item.Color, "#7C8492");
    groupColor.Visibility = item.Color == null ? Visibility.Collapsed : Visibility.Visible;
    number.Text = item.Number.ToString();
    ToolTip = item.Name;
    group.Text = item.Group;
    group.Visibility = item.Group.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    Paint();
   }

   internal void Paint() {
    if (item is null || !item.Owner.cards.TryGetValue(item.Id, out var card)) return;
    var selected = item.Owner.cue == item.Id;
    var current = item.Owner.onScreen == item.Id;
    live.Visibility = current ? Visibility.Visible : Visibility.Collapsed;
    title.Foreground = selected ? Ui.Sky : Ui.Text;
    frame.BorderBrush = selected ? Ui.Sky : current ? Ui.Live : IsMouseOver ? Ui.Edge : Brushes.Transparent;
    var state = current ? LiveLabel : selected ? T("Selected") : "";
    AutomationProperties.SetItemStatus(this, state);
    if (card.Thumbnail == null || (ReferenceEquals(card.Thumbnail, scene) && ReferenceEquals(card.Back, behind))) return;
    preview.Behind = behind = card.Back;
    scene = card.Thumbnail;
    preview.Preview(scene.Seen());
   }
  }

  void UpdateFilm() {
   foreach (var row in visibleCells) row.Paint();
  }

  void IndexSlides() {
   var entries = new List<FilmEntry>();
   Guid? section = null;
   foreach (var (slide, group) in WallEdits.Order(Now)) {
    string heading = group != null && section != group.Id &&
      (group.Name != slide.Name || group.CueIds.Length > 1) ? group.Name : "";
    entries.Add(new FilmEntry(this, slide.Id, entries.Count + 1, heading, slide.Name, group?.Color));
    section = group?.Id;
   }
   if (!entries.SequenceEqual(filmRows)) {
    followingSelection = true;
    try { film.ItemsSource = filmRows = entries.ToArray(); }
    finally { followingSelection = false; }
   }
   FollowFilm();
  }

  void FollowFilm() {
   if (film.SelectedItem is FilmEntry shown && shown.Id == cue) return;
   var selected = Array.FindIndex(filmRows, row => row.Id == cue);
   if (selected < 0) return;
   followingSelection = true;
   try {
    film.SelectedIndex = selected;
    film.ScrollIntoView(filmRows[selected]);
   } finally { followingSelection = false; }
  }

  void BrowseSlide(Guid id) {
   if (followingSelection || !cards.ContainsKey(id)) return;
   Do(() => {
    CloseFloat();
    EndWords();
    Settle();
    Open(id);
   });
   FollowFilm();
  }

  void MakeDesk() {
   Background = Ui.Ground;
   var navigation = new DockPanel { Margin = new Thickness(12, 0, 5, 0) };
   var head = new DockPanel { Height = 44, Margin = new Thickness(4, 0, 3, 0) };
   DockPanel.SetDock(head, Dock.Top);
   navigation.Children.Add(head);
   void action(Button b) {
    b.Padding = new Thickness(0);
    b.Width = 32;
    b.Height = 32;
    b.VerticalAlignment = VerticalAlignment.Center;
    DockPanel.SetDock(b, Dock.Right);
    head.Children.Add(b);
   }
   action(Tap("\uE710", null, "Add a slide", AddSlide));
   action(duplicateSlide = Tap("\uE8C8", null, "Duplicate this slide", TwinSlide));
   head.Children.Add(Ui.Words("Slides", 17, Ui.Text, true));

   film.ItemContainerStyle = (Style)m.Resources["SlideItem"];
   film.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(FilmCell)) };
   AutomationProperties.SetName(film, T("Slides"));
   ScrollViewer.SetCanContentScroll(film, true);
   ScrollViewer.SetHorizontalScrollBarVisibility(film, ScrollBarVisibility.Disabled);
   ScrollViewer.SetVerticalScrollBarVisibility(film, ScrollBarVisibility.Auto);
   VirtualizingPanel.SetIsVirtualizing(film, true);
   VirtualizingPanel.SetScrollUnit(film, ScrollUnit.Pixel);
   VirtualizingPanel.SetVirtualizationMode(film, VirtualizationMode.Recycling);
   film.SizeChanged += (_, e) => {
    if (e.HeightChanged && e.NewSize.Height > 0 && film.SelectedItem is FilmEntry current)
     film.ScrollIntoView(current);
   };
   film.SelectionChanged += (_, _) => {
    if (film.SelectedItem is FilmEntry item) BrowseSlide(item.Id);
   };
   film.PreviewMouseLeftButtonUp += (_, e) => {
    if (!fitted && e.OriginalSource is DependencyObject source &&
        ItemsControl.ContainerFromElement(film, source) is ListBoxItem { DataContext: FilmEntry row })
     BrowseSlide(row.Id);
   };
   film.PreviewKeyDown += (_, e) => {
    if (e.Key is Key.Enter or Key.Space && film.SelectedItem is FilmEntry item) {
     e.Handled = true;
     BrowseSlide(item.Id);
     Focus();
    }
   };
   navigation.Children.Add(film);
   SetRowSpan(navigation, 2);
   Children.Add(navigation);

   var tools = new DockPanel { Height = 44, Margin = new Thickness(6, 0, 10, 0) };
   var insert = new StackPanel { Orientation = Orientation.Horizontal };
   var slide = new StackPanel { Orientation = Orientation.Horizontal };
   void add(StackPanel target, Button button) {
    button.VerticalAlignment = VerticalAlignment.Center;
    button.Height = 32;
    if (button.Content is StackPanel group && group.Children.OfType<TextBlock>().LastOrDefault() is TextBlock title)
     insertTools.Add((button, title));
    target.Children.Add(button);
   }
   add(insert, Tap("\uE8D2", "Words", "Add words", AddWords));
   Button shapes = null!;
   shapes = Tap("", "Shape", "Add a shape", () => ShapeTray(shapes));
   var shape = (StackPanel)shapes.Content;
   shape.Children.Insert(0, Ui.Picture("Shapes"));
   ((TextBlock)shape.Children[1]).Margin = new Thickness(7, 0, 0, 0);
   add(insert, shapes);
   add(insert, Tap("\uE91B", "Picture", "Add a picture", () => ChooseFile(false, f => AddFiles(f, null))));
   add(insert, Tap("\uE714", "Video", "Add a video", () => ChooseFile(true, f => AddFiles(f, null))));
   add(insert, drawKey = Tap("\uE76D", "Draw", "Draw by hand", () => Draw_(!drawing)));
   Button back = null!;
   back = Tap("\uE771", "Background", "Change the background", () => BackTray(At(back)));
   add(slide, back);
   add(slide, Tap("\uE790", "Looks", "Try looks on your own words", Looks));
   Button details = null!;
   details = Tap("\uE70F", "Slide", "Name, notes and transition", () => SlideTray(At(details)));
   add(slide, details);
   DockPanel.SetDock(slide, Dock.Right);
   tools.Children.Add(slide);
   DockPanel.SetDock(insert, Dock.Left);
   tools.Children.Add(insert);
   liveNotice.HorizontalAlignment = HorizontalAlignment.Center;
   liveNotice.Margin = new Thickness(9, 0, 6, 0);
   liveNotice.Visibility = Visibility.Collapsed;
   tools.Children.Add(liveNotice);

   var canvas = new DockPanel();
   DockPanel.SetDock(tools, Dock.Top);
   canvas.Children.Add(tools);
   work.ColumnDefinitions.Add(new());
   work.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
   work.Children.Add(view);
   SetColumn(inspection, 1);
   work.Children.Add(inspection);
   canvas.Children.Add(work);
   SetColumn(canvas, 1);
   Children.Add(canvas);

   void fit(double width) {
    ColumnDefinitions[0].Width = new GridLength(Math.Clamp(Math.Round(width * .16), 172, 246));
    var compact = width < 1180;
    duplicateSlide.Visibility = width < 1090 ? Visibility.Collapsed : Visibility.Visible;
    foreach (var (button, label) in insertTools) {
     button.Padding = new Thickness(compact ? 7 : 10, 3, compact ? 7 : 10, 3);
     label.FontSize = compact ? 12 : 13;
     // Tooltips and accessible names stay in place when labels stop fitting.
     label.Visibility = width < 966 ? Visibility.Collapsed : Visibility.Visible;
    }
   }
   SizeChanged += (_, _) => fit(ActualWidth);
   fit(m.ActualWidth);
  }

  // Side tools get a dedicated column. The slide fits the remaining area
  // without placing the color picker or a form over the operator's work.
  void MountInspector(ScrollViewer content) {
   tray = new Border {
    Child = content, Background = Ui.Panel, CornerRadius = new CornerRadius(16),
    Padding = new Thickness(14, 10, 12, 14), Width = 300, Margin = new Thickness(12, 0, 12, 8)
   };
   inspection.Content = tray;
  }

  void SetFocusPlane(bool isolated) {
   if (fitted == isolated) return;
   fitted = isolated;
   Crisp();
   marks.InvalidateVisual();
  }

  void FitWorkspace() {
   Place(false);
   var bounds = wholeWall ? all : fitted ? new Rect(Current.At, new Size(SW, SH)) : aim;
   if (wordsFrame != null && Picked is Element text) {
    Canvas.SetLeft(wordsFrame, Current.At.X + text.X);
    Canvas.SetTop(wordsFrame, Current.At.Y + text.Y);
   }
   Aim(bounds, 0);
   Settled();
  }
 }
}
