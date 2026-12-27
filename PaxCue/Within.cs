using System.Windows;
using System.Windows.Media;
namespace PresenterStudio;
public partial class MainWindow{
 /// <summary>Every control of one kind inside another, itself first.</summary>
 static IEnumerable<T> Within<T>(DependencyObject root) where T:DependencyObject{if(root is T t)yield return t;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var c in Within<T>(VisualTreeHelper.GetChild(root,i)))yield return c;}
}
/// <summary>Whether something can be seen, itself and everything around it.</summary>
static class Sight{
#if MAC
 internal static bool Shown(this UIElement e)=>e.IsEffectivelyVisible;
#else
 internal static bool Shown(this UIElement e)=>e.IsVisible;
#endif
}
