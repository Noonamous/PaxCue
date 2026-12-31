using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow {
 static Border OperatorPane(FrameworkElement child, double padding = 15) => new() {
  Background = Ui.Panel, CornerRadius = new CornerRadius(14), Padding = new Thickness(padding), Child = child
 };

 static T OperatorField<T>(T control) where T : Control {
  control.MinHeight = 34;
  control.FontSize = 14;
  return control;
 }

 static FrameworkElement ScheduleHeading(string title, Button action) {
  var row = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
  DockPanel.SetDock(action, Dock.Right);
  action.Margin = new Thickness(8, 0, 0, 0);
  row.Children.Add(action);
  row.Children.Add(Ui.Words(title, 17, Ui.Text, true));
  return row;
 }

 static void ScheduleList(ListBox list) {
  list.Background = Ui.Clear;
  list.BorderThickness = new Thickness(0);
  list.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(ScheduleLine)) };
  ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
  ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Auto);
  VirtualizingPanel.SetIsVirtualizing(list, true);
  VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
 }

 sealed record ScheduleItem(string Time, string Caption, string Name, string Detail, string? Color) {
  public override string ToString() => $"{Time}   {Caption}   {Name}   {Detail}";
 }

 sealed class ScheduleLine : Grid {
  readonly TextBlock time = Ui.Words("", 15, Ui.Text, true);
  readonly TextBlock caption = Ui.Words("", 12, Ui.Soft);
  readonly TextBlock name = Ui.Words("", 14, Ui.Text, true);
  readonly TextBlock detail = Ui.Words("", 13, Ui.Soft);
  readonly Border swatch = new() { Width = 9, Height = 9, CornerRadius = new CornerRadius(3) };

  public ScheduleLine() {
   ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(98) });
   ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
   ColumnDefinitions.Add(new ColumnDefinition());
   Margin = new Thickness(0, 3, 0, 3);
   var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
   clock.Children.Add(time);
   clock.Children.Add(caption);
   Children.Add(clock);
   swatch.Margin = new Thickness(0, 0, 10, 0);
   Grid.SetColumn(swatch, 1);
   Children.Add(swatch);
   var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
   info.Children.Add(name);
   info.Children.Add(detail);
   Grid.SetColumn(info, 2);
   Children.Add(info);
   DataContextChanged += (_, e) => {
    if (e.NewValue is not ScheduleItem item) return;
    time.Text = item.Time;
    caption.Text = item.Caption;
    name.Text = item.Name;
    detail.Text = item.Detail;
    caption.Visibility = item.Caption == "" ? Visibility.Collapsed : Visibility.Visible;
    detail.Visibility = item.Detail == "" ? Visibility.Collapsed : Visibility.Visible;
    swatch.Visibility = item.Color == null ? Visibility.Collapsed : Visibility.Visible;
    swatch.Background = item.Color == null ? Ui.Clear : ToneOr(item.Color, "#41454B");
    ToolTip = item.ToString();
    AutomationProperties.SetName(this, item.ToString());
   };
  }
 }

 // This is a read-only scale of the draft. Selection, marker movement, seek and
 // playback still go through the original validated commands.
 sealed class MarkerScale : FrameworkElement {
  (double At, SolidColorBrush Ink)[] points = [];
  double duration;
  int selected = -1;
  internal MarkerScale() {
   Height = 59;
   IsHitTestVisible = false;
   Margin = new Thickness(0, 0, 0, 6);
  }
  internal void SetPoints(IEnumerable<TimelineEvent> events, Dictionary<CuePointer, string> colors) {
   points = events.Select(e => (e.At, e.Take != null && colors.TryGetValue(e.Take, out var color)
    ? ToneOr(color, "#ACD0FF") : Ui.Sky)).ToArray();
   InvalidateVisual();
  }
  internal void SetLength(string text) {
   bool valid = double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
    || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
   duration = valid && double.IsFinite(value) && value is > 0 and <= 86400 ? value : 0;
   InvalidateVisual();
  }
  internal void SelectMarker(int index) {
   selected = index;
   InvalidateVisual();
  }
  protected override void OnRender(DrawingContext dc) {
   var width = ActualWidth;
   if (width < 70 || duration <= 0) return;
   const double left = 6;
   var inner = width - 12;
   int divisions = Math.Clamp((int)(inner / 82), 1, 5);
   var pen = new Pen(Ui.Edge, 1);
   dc.DrawLine(pen, new Point(left, 22.5), new Point(width - left, 22.5));
   var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
   var type = new Typeface(Ui.Face, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
   for (var i = 0; i <= divisions; i++) {
    double x = Math.Round(left + inner * i / divisions) + .5;
    dc.DrawLine(pen, new Point(x, 17), new Point(x, 29));
    double at = duration * i / divisions;
    var text = at == Math.Truncate(at) && duration >= 60
     ? AutomationClock(at) : AutomationSeconds(Math.Round(at, 2)) + " s";
    var label = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, type, 12, Ui.Soft, dpi);
    dc.DrawText(label, new Point(Math.Clamp(x - label.Width / 2, 0, Math.Max(0, width - label.Width)), 33));
   }
   for (int i = 0; i < points.Length; i++) {
    var (at, ink) = points[i];
    if (!double.IsFinite(at) || at < 0) continue;
    var x = Math.Round(left + inner * Math.Min(1, at / duration));
    var brush = at > duration ? Ui.Bad : ink;
    dc.DrawRectangle(brush, null, new Rect(x - 1, 10, 2, 18));
    dc.DrawEllipse(brush, null, new Point(x, 9), 4.5, 4.5);
   }
   if (selected >= 0 && selected < points.Length && double.IsFinite(points[selected].At)) {
    var x = Math.Round(left + inner * Math.Clamp(points[selected].At / duration, 0, 1));
    dc.DrawEllipse(null, new Pen(Ui.Text, 1.5), new Point(x, 9), 6.5, 6.5);
   }
  }
 }

 static FrameworkElement AutomationFooter(params Button[] buttons) {
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  foreach (var button in buttons) {
   button.Margin = new Thickness(8, 0, 0, 0);
   button.MinHeight = 34;
   button.Padding = new Thickness(14, 6, 14, 7);
   actions.Children.Add(button);
  }
  return actions;
 }

 static FrameworkElement TimelineProgress(out Action<double> set) {
  var bar = new Grid { Height = 5, Margin = new Thickness(0, 0, 0, 4) };
  bar.Children.Add(new Border { Background = Ui.Edge, CornerRadius = new CornerRadius(3) });
  var fill = new Border {
   HorizontalAlignment = HorizontalAlignment.Left, Background = Ui.Sky, CornerRadius = new CornerRadius(3)
  };
  bar.Children.Add(fill);
  double progress = 0;
  bar.SizeChanged += (_, e) => fill.Width = e.NewSize.Width * progress;
  set = value => {
   progress = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
   fill.Width = bar.ActualWidth * progress;
  };
  return bar;
 }
}
