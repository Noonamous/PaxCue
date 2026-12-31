using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace PresenterStudio;

public partial class MainWindow {
 sealed partial class ChartMode {
  void AttachChartNavigation() {
   scroll.PreviewMouseWheel += (_, _) => StopFollowingChart();
   scroll.PreviewKeyDown += (_, e) => {
    if (e.Key is Key.PageUp or Key.PageDown or Key.Home or Key.End or Key.Up or Key.Down or Key.Tab)
     StopFollowingChart();
   };
   scroll.ScrollChanged += (_, e) => {
    if (!ReferenceEquals(e.OriginalSource, scroll) || e.VerticalChange == 0) return;
    var target = revealOffset;
    revealOffset = null;
    if (target.HasValue && Math.Abs(target.Value - e.VerticalOffset) <= 1) return;
    if (e.ViewportHeightChange == 0 && e.ExtentHeightChange == 0) StopFollowingChart();
   };
   scroll.SizeChanged += (_, _) => RevealLivePart();
  }

  // Search stays in Chart. Compact Pax uses a drawer, Classic keeps its list open.
#if PAX_CLASSIC
  bool ChartBrowserOpen => false;
#else
  bool ChartBrowserOpen => drawer;
#endif
  internal bool SongNavigation(Key key, ModifierKeys modifiers) {
   if (modifiers == ModifierKeys.Control && key == Key.F) {
#if PAX_CLASSIC
    search.Focus();
    search.SelectAll();
#else
    ShowSongs(true);
#endif
    return true;
   }
   if (key != Key.Escape) return false;
   if (search.IsKeyboardFocusWithin && search.Text.Length > 0) { search.Clear(); return true; }
#if !PAX_CLASSIC
   if (drawer) { ShowSongs(false); return true; }
#endif
   return false;
  }

  // Follow only while the operator is following the take. Browsing by mouse,
  // scrollbar, keyboard or explicit selection wins until a new local take.
  bool followChart = true;
  Guid? readingEntry;
  DispatcherOperation? reveal;
  double? revealOffset;
  void StopFollowingChart() {
   followChart = false;
   reveal?.Abort();
   reveal = null;
  }
  void RevealLivePart() {
   reveal?.Abort();
   if (!followChart || lastLive < 0 || !open) return;
   reveal = m.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => {
    reveal = null;
    if (!open || m.chartMode != this || !followChart || pending != null || ChartBrowserOpen ||
        inspector.IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox || search.IsKeyboardFocusWithin) return;
    int live = LiveAt();
    if (live < 0 || live >= cards.Count || live != lastLive || scroll.ViewportHeight < 1) return;
    var current = cards[live].Card;
    if (!current.IsLoaded || current.ActualHeight < 1) return;
    double top(FrameworkElement item) => item.TranslatePoint(new Point(), scroll).Y + scroll.VerticalOffset;
    // Leave whole rows above the live part where they fit. An oversized
    // section starts at its heading instead of hiding the first lines.
    double first = top(current);
    double needed = first + current.ActualHeight + 6 - scroll.ViewportHeight;
    double offset = 0;
    if (needed > 0) {
     offset = Math.Max(0, first - 5);
     foreach (var item in page.Children.OfType<FrameworkElement>()) {
      if (item == current) break;
      double y = top(item) - 1;
      if (y >= needed) { offset = y; break; }
     }
    }
    offset = Math.Min(scroll.ScrollableHeight, Math.Round(offset));
    if (Math.Abs(offset - scroll.VerticalOffset) < 1) return;
    revealOffset = offset;
    scroll.ScrollToVerticalOffset(offset);
   }));
  }

  void FlushAudienceSamples() {
   previewDelay.Stop();
   var render = pendingPreview;
   pendingPreview = null;
   if (open) render?.Invoke();
  }

  // The chart inspector can be shorter than its content. Give keyboard users
  // the same access to the actual preview as someone scrolling with a mouse.
  Button PreviewJump(Panel faces) {
   var jump = m.Mini("Preview", () => {
    FlushAudienceSamples();
    if (faces.Children.OfType<FrameworkElement>().FirstOrDefault() is not { } first) return;
    sideScroll.UpdateLayout();
    if (first.Focusable) first.Focus();
    first.BringIntoView();
   }, "Audience slides");
   AutomationProperties.SetName(jump, T("Audience slides"));
   jump.Margin = new Thickness(6, 0, 0, 0);
   jump.Padding = new Thickness(9, 3, 9, 4);
   DockPanel.SetDock(jump, Dock.Right);
   return jump;
  }

  void NameAudienceSample(Grid view, string description) {
   view.Focusable = true;
   view.FocusVisualStyle = (Style)m.FindResource("OperatorFocus");
   view.ToolTip = description;
   KeyboardNavigation.SetIsTabStop(view, true);
   AutomationProperties.SetName(view, T("Audience slides") + ", " + description);
  }
 }
}
