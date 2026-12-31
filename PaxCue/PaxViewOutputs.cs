using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace PresenterStudio;

public partial class MainWindow
{
    // A taken cue, open local confidence window and active physical/network
    // destination are three different facts. Never infer a route from a take.
    readonly record struct Signal(string Label, string Icon, Brush Ink, string Detail);

    Signal DeskSignal()
    {
        if(displayLosses.Count>0)
            return new(T("Screen lost"),"\uE7BA",Bad,T("A display disconnected. Confirm the destination before reopening."));
        if(CaptureAlert)
            return new(CaptureAlertLabel,"\uE7BA",Bad,(StreamInterrupted?StreamWarning():"")+(StreamInterrupted&&RecordingInterrupted?"    ":"")+(RecordingInterrupted?T("Check the saved recording before continuing."):""));
        if(recoveryFailed||decoderErrors>0)
            return new(T("Check status"),"\uE7BA",Bad,T("Check recovery and playback errors"));
        if((streamOpening||streamEnding)&&!StreamSending)
            return new(T(streamEnding?"Finishing":"Connecting"),"\uE895",Warn,T("Check the streaming connection before closing."));
        if(liveStream!=null||ndi!=null||outputs.Any(pair=>!pair.Value.Off&&destinations.ContainsKey(pair.Key)))
            return new(T("Output on"),"\uE7F4",Good,T("A display or network output is active. Check the signal at its destination."));
        if(outputs.Values.Any(o=>!o.Off))
            return new(T("Local preview"),"\uE8B2",Ui.Sky,T("Pictures are open in local windows. No display or network output is active."));
        if(outputs.Count>0)
            return new(T("Picture off"),"\uE8B2",Warn,T("Output windows are open with their pictures turned off."));
        return new(T("Rehearsal"),"\uE72E",Ui.Sky,T("Audience and stage screens are off. Open output status."));
    }

    // Match the numbers in the actual test pattern. This graphic never
    // opens a monitor or guesses the physical placement of a display.
    static FrameworkElement ScreenNumber(int number, bool primary=false)
    {
        var shape=new StackPanel{
            Width=62,Margin=new Thickness(2,6,16,6),VerticalAlignment=VerticalAlignment.Center
        };
        var ink=primary?TextMuted:Ui.Sky;
        var label=Ui.Words(number.ToString(),17,ink,true);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        label.VerticalAlignment=VerticalAlignment.Center;
        shape.Children.Add(new Border{BorderBrush=ink,BorderThickness=new Thickness(1.25),
            Height=35,CornerRadius=new CornerRadius(5),Background=primary?Ui.House:Ui.Blue,Child=label});
        shape.Children.Add(new Border{Background=ink,Height=4,Width=2});
        shape.Children.Add(new Border{Background=ink,Height=1.5,Width=22,CornerRadius=new CornerRadius(1)});
        AutomationProperties.SetName(shape,string.Format(T("Screen {0}"),number));
        return shape;
    }

    static Border SignalLabel(string name,Brush ink)
    {
        var text=Ui.Words(name,13,ink,true);
        text.MinHeight=20;text.VerticalAlignment=VerticalAlignment.Center;
        var marker=new Border{Width=7,Height=7,Background=ink,CornerRadius=new CornerRadius(4),Margin=new Thickness(0,1,7,0)};
        var status=new StackPanel{Orientation=Orientation.Horizontal};
        status.Children.Add(marker);status.Children.Add(text);
        var holder=new Border{Child=status,Margin=new Thickness(6,0,10,0),VerticalAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(holder,T(name));
        return holder;
    }
}
