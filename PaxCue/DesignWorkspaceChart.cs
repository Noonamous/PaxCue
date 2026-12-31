using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow {
 sealed partial class ChartMode {
  static ChartInk DeskInk => new(Ui.Text, Ui.Sky, Ui.Soft, Ui.Soft);
  readonly Border details = new() {
   Background = Ui.Panel, CornerRadius = new CornerRadius(14),
   Margin = new Thickness(0, 10, 10, 10)
  };
  readonly Border songShelf = new() { Background = Ui.Panel };
  readonly Border shade = new() { Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), Visibility = Visibility.Collapsed };
  Button browse = null!;
  readonly TextBlock browseTitle = new() {
   MaxWidth = 148, TextTrimming = TextTrimming.CharacterEllipsis,
   Foreground = Ui.Text, VerticalAlignment = VerticalAlignment.Center
  };
  void NameChart(Presentation? selected) {
   // A compact chart can scroll past the heading and has no persistent song
   // list. Keep the edited song identifiable even when another song is live.
   string title = selected?.Title ?? T("Songs");
   if (browseTitle.Text == title) return;
   browseTitle.Text = title;
   var help = title + "\n" + T("Find a song (Ctrl+F)");
   browse.ToolTip = help;
   AutomationProperties.SetHelpText(browse,help);
   AutomationProperties.SetAcceleratorKey(browse,"Ctrl+F");
  }
  bool drawer;

  // At minimum width there may already be a live monitor at the right.
  // Keep the two views that need to be read together (chart and lines)
  // on screen. Make the playlist a dismissible keyboard-accessible drawer.
  void ArrangeStudio(Grid layout, StackPanel tools, DockPanel list) {
   layout.Background = Ui.Ground;
   AttachChartNavigation();
   layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(222) });
   layout.ColumnDefinitions.Add(new ColumnDefinition());
   layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(316) });
   Grid.SetColumn(details, 2);
   details.Child = inspector;
   layout.Children.Add(details);
   Grid.SetColumnSpan(shade, 3);
   layout.Children.Add(shade);
   songShelf.Child = list;
   layout.Children.Add(songShelf);
   browse = m.Mini("Songs", () => ShowSongs(!drawer), "Find a song (Ctrl+F)");
   var chosen = new StackPanel { Orientation = Orientation.Horizontal };
   var openSongs = Ui.Glyph("\uE8FD", 13, Ui.Sky);
   openSongs.Margin = new Thickness(0,0,7,0);
   chosen.Children.Add(openSongs);
   chosen.Children.Add(browseTitle);
   var more = Ui.Glyph("\uE70D", 10, Ui.Soft);
   more.Margin = new Thickness(10,0,0,0);
   chosen.Children.Add(more);
   browse.Content = chosen;
   browse.Margin = new Thickness(0,0,8,0);
   browse.Visibility = Visibility.Collapsed;
   tools.Children.Insert(0, browse);
   shade.MouseDown += (_, e) => { ShowSongs(false); e.Handled = true; };
   songs.PreviewMouseLeftButtonUp += (_, e) => {
    if (drawer && e.OriginalSource is DependencyObject target &&
        ItemsControl.ContainerFromElement(songs, target) is ListBoxItem { IsSelected: true })
     ShowSongs(false);
   };
   songs.PreviewKeyDown += (_, e) => {
    if (drawer && e.Key is Key.Enter or Key.Space) { ShowSongs(false); e.Handled = true; }
   };
   layout.SizeChanged += (_, _) => {
    double width = layout.ActualWidth;
    bool small = width < 984, changed = narrow != small;
    layout.ColumnDefinitions[0].Width = new GridLength(small ? 0 : Math.Clamp(Math.Round(width * .21), 210, 260));
    layout.ColumnDefinitions[2].Width = new GridLength(Math.Clamp(Math.Round(width * .305), 286, 356));
    page.Margin = new Thickness(small ? 16 : 22, small ? 10 : 16, small ? 16 : 22, 32);
    if (!changed) return;
    narrow = small;
    browse.Visibility = small ? Visibility.Visible : Visibility.Collapsed;
    songShelf.Width = small ? 268 : double.NaN;
    songShelf.HorizontalAlignment = small ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
    Grid.SetColumnSpan(songShelf, small ? 3 : 1);
    ShowSongs(false);
    // A resize must never rebuild an active, unsaved line editor.
    DrawPage();
   };
  }

  void ShowSongs(bool show) {
   bool returnFocus = drawer && !show && songShelf.IsKeyboardFocusWithin;
   drawer = narrow && show;
   songShelf.Visibility = !narrow || drawer ? Visibility.Visible : Visibility.Collapsed;
   shade.Visibility = drawer ? Visibility.Visible : Visibility.Collapsed;
   KeyboardNavigation.SetTabNavigation(songShelf, drawer ? KeyboardNavigationMode.Cycle : KeyboardNavigationMode.Continue);
   AutomationProperties.SetItemStatus(browse, drawer ? T("Open") : "");
   if (show) { search.Focus(); search.SelectAll(); }
   else if (returnFocus && narrow) browse.Focus();
  }

  FrameworkElement AudienceSample(Cue cue, bool blank) {
   var face = new Surface();
   face.Preview(cue);
   AutomationProperties.SetName(face, blank ? T("Band only") : cue.Name);
   var view = new Grid {
    Background = Brushes.Black, Margin = new Thickness(0, 3, 0, 9)
   };
   NameAudienceSample(view, blank ? T("Band only") : cue.Name);
   view.Children.Add(new DesignPreview(face));
   if (blank) {
    var caption = Small("Band only", 13, Ui.Text);
    view.Children.Add(new Border {
     HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
     Background = Ui.Panel, Padding = new Thickness(10, 5, 10, 5), CornerRadius = new CornerRadius(5),
     Child = caption
    });
   }
   return view;
  }
 }
}
