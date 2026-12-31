using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace PresenterStudio;

sealed partial class LivingMaker {
 readonly TextBlock layerCount = Ui.Words("", 13, Ui.Soft);
 Guid? layerInView;
 ScrollViewer? layerFields;

 // Keep the selected layer's controls immediately accessible even when a
 // painting has many strokes. The stack and its properties scroll separately.
 void PlaceLayers(DockPanel root, FrameworkElement brushes, StackPanel fields) {
  var layers = new DockPanel { Margin = new Thickness(14, 0, 12, 10) };
  var label = new DockPanel { Margin = new Thickness(0, 13, 0, 8) };
  DockPanel.SetDock(layerCount, Dock.Right);
  label.Children.Add(layerCount);
  label.Children.Add(Ui.Words("Layers", 17, Ui.Text, true));
  DockPanel.SetDock(label, Dock.Top);
  layers.Children.Add(label);
  var stack = new ScrollViewer {
   Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
  };
  AutomationProperties.SetName(stack, Ui.T("Layers"));
  DockPanel.SetDock(stack, Dock.Top);
  layers.Children.Add(stack);
  layerFields = new ScrollViewer {
   Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
  };
  layers.Children.Add(layerFields);
  var inspector = new Border {
   Background = Ui.Panel, Width = 306, CornerRadius = new CornerRadius(16),
   Child = layers, Margin = new Thickness(0, 10, 10, 10)
  };
  DockPanel.SetDock(inspector, Dock.Right);
  root.Children.Add(inspector);
  root.SizeChanged += (_, _) => {
   brushes.Width = Math.Clamp(Math.Round(root.ActualWidth * .215), 246, 326);
   inspector.Width = Math.Clamp(Math.Round(root.ActualWidth * .23), 254, 350);
   name.Width = root.ActualWidth < 1050 ? 158 : 204;
   maker.Width = root.ActualWidth < 1050 ? 130 : 162;
  };
  layers.SizeChanged += (_, _) => stack.MaxHeight = Math.Clamp(layers.ActualHeight * .3, 105, 254);
 }

 void ShowLayer(Button button, Guid id) {
  if (picked != id || layerInView == id) return;
  layerInView = id;
  layerFields?.ScrollToTop();
  button.Loaded += (_, _) => { if (picked == id) button.BringIntoView(); };
 }
}
