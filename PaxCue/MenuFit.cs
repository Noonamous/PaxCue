using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace PresenterStudio;

public partial class MainWindow
{
    // Whether an open menu shows all its rows without scrolling.
    // Every ScrollViewer keeps its scroll bars in the tree, folded away when all
    // fits. So a bar counts only when it shows, and anything left to scroll to
    // counts even when no bar shows it.
    internal static (bool Fits,string Detail) MenuFit(MenuItem menu,FrameworkElement surface)
    {
        var rows=menu.Items.OfType<MenuItem>().ToArray();
        var bars=Within<ScrollBar>(surface).ToArray();
        var views=Within<ScrollViewer>(surface).ToArray();
        static bool Inside(MenuItem row,FrameworkElement area)
        {
            var at=row.TranslatePoint(new Point(),area);
            return at.Y>=-1&&at.Y+row.ActualHeight<=area.ActualHeight+1&&
                   at.X>=-1&&at.X+row.ActualWidth<=area.ActualWidth+1;
        }
        bool whole=rows.All(row=>row.ActualHeight>=29&&Inside(row,surface));
        bool seen=surface.IsVisible&&rows.Length>0&&rows.All(row=>row.IsVisible);
        bool clear=!bars.Any(bar=>bar.IsVisible);
        bool still=views.All(v=>v.ScrollableHeight<=.01&&v.ScrollableWidth<=.01);
        bool open=Within<ScrollContentPresenter>(surface).All(pane=>
            rows.Where(pane.IsAncestorOf).All(row=>Inside(row,pane)));
        string detail=$"rows {rows.Length} whole {whole}, seen {seen}, no bar {clear}, nothing to scroll {still}, inside view {open}; "+
            $"surface {surface.ActualWidth:0.##}x{surface.ActualHeight:0.##}, lowest row {rows.Select(r=>r.ActualHeight).DefaultIfEmpty().Min():0.##}; "+
            string.Join("; ",bars.Select(b=>$"bar {b.Orientation} {b.Visibility} visible {b.IsVisible} {b.ActualWidth:0.##}x{b.ActualHeight:0.##}")
                .Concat(views.Select(v=>$"view {v.ViewportWidth:0.##}x{v.ViewportHeight:0.##} of {v.ExtentWidth:0.##}x{v.ExtentHeight:0.##} at {v.HorizontalOffset:0.##},{v.VerticalOffset:0.##}")));
        return (whole&&seen&&clear&&still&&open,detail);
    }
}
