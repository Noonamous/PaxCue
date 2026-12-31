#if !MAC
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // The compatibility protocol grants control and reads private notes without
    // authenticating a client. A saved interface address is not proof of identity.
    // Leave legacy settings intact but never start or restore a LAN listener.
    const string LocalControllerNotice="Local programs can read private notes and stage messages, edit the service and take slides without a password.";
    const string InactiveController="Saved network access is off. Turn on local access to replace the saved address.";
    static bool LocalController(NetworkControl setting)=>
        setting.Valid&&(setting.Address is "" or "127.0.0.1")&&(setting.Only is "" or "127.0.0.1");

    void StartShowApi(NetworkControl setting)
    {
        if(!LocalController(setting))throw new ArgumentException(InactiveController);
        if(showApi?.Port==setting.Port)return;
        // Never construct a listener from an address in a portable folder.
        var next=new ShowApiServer(HandleShowApi,IPAddress.Loopback,setting.Port);
        try{next.Start();}catch{next.Dispose();throw;}
        StopShowApi();
        showApi=next;
    }
    void ResumeShowApi()
    {
        if(verify)return;
        RestoreLocalController();
    }
    void RestoreLocalController()
    {
        if(sessionPrefs.Network is not NetworkControl setting)return;
        if(!LocalController(setting)){state.Text=T(InactiveController);return;}
        try{StartShowApi(setting);}
        catch(Exception error) when(error is SocketException or ArgumentException)
        {state.Text=T("Controller unavailable. It will retry at startup.");}
    }

    void NetworkControlPanel()
    {
        var panel=new StackPanel{Margin=new Thickness(20)};
        var w=Dialog("Companion and other controllers",panel,550,500);
        var status=Ui.Words("",15,Ui.Text,true);
        AutomationProperties.SetName(status,T("Controller status"));
        LiveRegions.Region(status);
        panel.Children.Add(status);
        panel.Children.Add(Note("In Companion, choose ProPresenter and use 127.0.0.1 with this port."));
        var warning=Note(LocalControllerNotice);
        warning.Foreground=Warn;
        panel.Children.Add(warning);
        var legacy=Note(InactiveController);
        legacy.Foreground=Warn;panel.Children.Add(legacy);
        panel.Children.Add(Label("Port"));
        var port=new TextBox{Text=(sessionPrefs.Network?.Port??ShowApiServer.DefaultPort).ToString(),
            MinHeight=34,VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(port,T("Port"));
        panel.Children.Add(port);
        var feedback=Note("");
        feedback.Foreground=Warn;feedback.Visibility=Visibility.Collapsed;
        LiveRegions.Region(feedback,AutomationLiveSetting.Assertive);
        void error(string message)
        {
            feedback.Text=T(message);
            feedback.Visibility=message==""?Visibility.Collapsed:Visibility.Visible;
        }
        var row=new WrapPanel{Margin=new Thickness(0,14,0,0)};
        Button on=null!,off=null!,copy=null!;
        bool clearPending=false;
        void show()
        {
            bool open=showApi!=null;
            bool blocked=sessionPrefs.Network is { } saved&&!LocalController(saved);
            bool retry=!open&&!blocked&&sessionPrefs.Network!=null;
            var mode=T(open?"On":"Off");
            status.Text=T("This computer only")+"    "+mode+(open?"    "+showApi!.Address:"");
            AutomationProperties.SetItemStatus(status,mode);
            AutomationProperties.SetHelpText(status,open?showApi!.Address:T("This computer only"));
            status.Foreground=open?Good:blocked||retry?Warn:TextMuted;
            legacy.Visibility=blocked?Visibility.Visible:Visibility.Collapsed;
            off.Visibility=open||retry||blocked||clearPending?Visibility.Visible:Visibility.Collapsed;
            off.Content=T(blocked||clearPending?"Clear saved address":"Turn off");
            copy.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            on.Visibility=!open||port.Text.Trim()!=showApi!.Port.ToString()?Visibility.Visible:Visibility.Collapsed;
            on.Content=T(open?"Apply changes":retry?"Retry":"Turn on");
        }
        bool remember(NetworkControl? choice)
        {
            sessionPrefs=sessionPrefs with{Network=choice};
            if(verify)return true;
            try{
                if(preferenceStore==null)throw new IOException();
                preferenceStore.Write(sessionPrefs);
                return true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // A stop always closes the listener even when the disk is full.
                StopShowApi();
                sessionPrefs=sessionPrefs with{Network=null};
                clearPending=true;
                error("The controller is off for now. Clear the saved address before restarting. Check that Preferences is writable.");
                return false;
            }
        }
        on=Primary(Btn("Turn on",()=>{
            error("");
            if(!int.TryParse(port.Text.Trim(),out var number)||number is <1024 or >65535)
            {error("Enter a port from 1024 to 65535.");port.Focus();return;}
            var pick=new NetworkControl(Port:number);
            try{StartShowApi(pick);}
            catch(SocketException){error("Cannot open this local port. Try another port.");show();return;}
            if(remember(pick))clearPending=false;
            show();
        }));
        row.Children.Add(on);
        off=Btn("Turn off",()=>{
            StopShowApi();error("");
            if(remember(null))clearPending=false;
            show();
        });
        row.Children.Add(off);
        copy=Btn("Copy address",()=>{if(showApi!=null){Clipboard.SetText(showApi.Address);copy.Content=T("Copied");}});
        row.Children.Add(copy);
        row.Children.Add(Btn("Close",w.Close));
        panel.Children.Add(row);
        panel.Children.Add(feedback);
        panel.Children.Add(Note("Local access stays on after restart until you turn it off."));
        port.TextChanged+=(_,_)=>{if(!clearPending)error("");copy.Content=T("Copy address");show();};
        show();
        if(sessionPrefs.Network is { } stored&&LocalController(stored)&&showApi==null)
            error("Controller unavailable. It will retry at startup.");
        Present(w);
    }
}
#endif
