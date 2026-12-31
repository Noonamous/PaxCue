using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Studio.Core;

namespace PresenterStudio;

public sealed partial class VisualEditor {
 DispatcherOperation? draftUpdate;
 Scene? draft;
 internal Scene DraftPreview => draft ?? author.Current;

 // Collapse a burst of edits into one sidebar redraw after input has drained.
 // The projection never enters the undo stack, document or output pipeline.
 void QueueDraft(Func<Scene> project) {
  draftUpdate?.Abort();
  var owner = author;
  var before = owner.Current;
  draftUpdate = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => {
   draftUpdate = null;
   if (!ReferenceEquals(owner, author) || !ReferenceEquals(before, author.Current)) return;
   Scene scene;
   try { scene = project(); }
   catch (Exception ex) when (ex is InvalidOperationException or System.IO.InvalidDataException or ArgumentException or OverflowException) {
    // A partial edit may still be invalid. Keep the last usable draft.
    return;
   }
   draft = scene;
   if (selected is Guid id && layerCaptions.TryGetValue(id, out var update) &&
       scene.Elements.FirstOrDefault(e => e.Id == id) is Element current) update(current);
   DraftChanged?.Invoke();
  }));
 }

 void ResetDraft() {
  draftUpdate?.Abort();
  draftUpdate = null;
  draft = null;
 }

 static TabItem InspectorTab(string name, FrameworkElement page, bool active = false) {
  // Keep the semantic Header as the stable name used for navigation.
  // A centered template lets long localized titles fit the narrow inspector.
  var title = new FrameworkElementFactory(typeof(TextBlock));
  title.SetValue(TextBlock.TextProperty, Ui.T(name));
  title.SetValue(TextBlock.FontSizeProperty, 13d);
  title.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
  var box = new FrameworkElementFactory(typeof(Viewbox));
  box.SetValue(Viewbox.StretchDirectionProperty, StretchDirection.DownOnly);
  box.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
  box.SetValue(FrameworkElement.MaxHeightProperty, 20d);
  box.AppendChild(title);
  var tab = new TabItem {
   Header = name, HeaderTemplate = new DataTemplate { VisualTree = box },
   Content = Page(page), IsSelected = active,
   ToolTip = Ui.T(name), Padding = new Thickness(3, 11, 3, 11)
  };
  AutomationProperties.SetName(tab, name);
  return tab;
 }

 void PlaceInspector(Grid area, TabControl tabs) {
  var frame = new Border {
   Background = Ui.Panel, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 10, 10, 10),
   Padding = new Thickness(7), Child = tabs
  };
  Grid.SetColumn(frame, 2);
  area.Children.Add(frame);
  area.SizeChanged += (_, _) => {
   var width = area.ActualWidth;
   area.ColumnDefinitions[0].Width = new GridLength(Math.Clamp(Math.Round(width * .17), 206, 272));
   area.ColumnDefinitions[2].Width = new GridLength(Math.Clamp(Math.Round(width * .254), 330, 398));
  };
 }

 // Keep all insertion tools one click away. Name them as room permits,
 // compacting them to icons before the formatting controls would be squeezed.
 FrameworkElement FormatTools(TextBlock arrangeLabel, Button fontButton) {
  var bar = new DockPanel { Margin = new Thickness(10, 7, 10, 7) };
  var labels = new List<(Button Key, TextBlock Label)>();
  foreach (var key in insertTools.Children.OfType<Button>()) {
   if (key.Content is not UIElement icon) continue;
   var label = Ui.Words(AutomationProperties.GetName(key), 13);
   label.Margin = new Thickness(7, 0, 0, 0);
   key.Content = null;
   var group = new StackPanel { Orientation = Orientation.Horizontal };
   group.Children.Add(icon);
   group.Children.Add(label);
   key.Content = group;
   labels.Add((key, label));
  }
  DockPanel.SetDock(arrangeKey, Dock.Right);
  bar.Children.Add(arrangeKey);
  DockPanel.SetDock(insertTools, Dock.Left);
  bar.Children.Add(insertTools);
  var contextual = new StackPanel { Orientation = Orientation.Horizontal };
  contextual.Children.Add(wordTools);
  contextual.Children.Add(shapeTools);
  contextual.Children.Add(slideTools);
  bar.Children.Add(contextual);
  var scroller = new ScrollViewer {
   Content = bar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
   VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
  };
  void adapt() {
   var width = scroller.ActualWidth;
   bool compact = width < 1100;
   double available = width - (wordTools.Visibility == Visibility.Visible ? 764 : 554);
   double needed = 34;
   foreach (var (key, label) in labels) {
    label.Visibility = Visibility.Visible;
    label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
    needed += 40 + label.DesiredSize.Width;
   }
   foreach (var (key, label) in labels) {
    var wide = available >= needed;
    label.Visibility = wide ? Visibility.Visible : Visibility.Collapsed;
    key.Width = wide ? double.NaN : compact ? 29 : 33;
    key.Padding = new Thickness(wide ? 9 : 0, 0, wide ? 9 : 0, 0);
   }
   arrangeLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
   arrangeKey.Width = compact ? 32 : 96;
   fontButton.Width = compact ? 112 : 142;
   fontShown.Width = compact ? 82 : 112;
  }
  scroller.SizeChanged += (_, _) => adapt();
  wordTools.IsVisibleChanged += (_, _) => adapt();
  return scroller;
 }
}
