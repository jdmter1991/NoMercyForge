using Forge.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Forge.Gui;

public partial class RosterLists {
    SavedRoster? privateLooks;
    string InstalledGame=>gameMode?destination:target;
    void LockLooks(){
        privateLooks=null;
        LooksButton.Content=File.Exists(PrivateLooks.FilePath)?"Unlock private textures…":"Protect private textures…";
        LooksButton.Visibility=lines.Any(x=>x.Pick.Disc=="Backlash" && x.Pick.Caw?.Slot is >=7 and <=14)
            && (File.Exists(PrivateLooks.FilePath)||PrivateLooks.CanCreate()) && PrivateLooks.Installed(InstalledGame)!=null
            ?Visibility.Visible:Visibility.Collapsed;
    }
    void ToggleLooks(object sender,RoutedEventArgs e){
        if(privateLooks!=null){LockLooks();return;}
        bool create=!File.Exists(PrivateLooks.FilePath);
        var dialog=new Window{Owner=this,Title=create?"Protect private textures":"Unlock private textures",Width=465,
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=Background,Foreground=Foreground,ResizeMode=ResizeMode.NoResize};
        var panel=new StackPanel{Margin=new Thickness(22)};
        dialog.Content=panel;
        panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Text=create?
            "Set a password of at least 12 characters. Forge will encrypt the private wrestler looks in Lists/Backlash.forgepack, verify the pack and remove those looks from Backlash Custom.json. Keep your password safe. There is no password reset.":
            "Unlock your Backlash textures for this export. Your password is never saved."});
        var first=new PasswordBox{Padding=new Thickness(8),Margin=new Thickness(0,12,0,8)};
        var second=new PasswordBox{Padding=new Thickness(8),Margin=new Thickness(0,5,0,8)};
        panel.Children.Add(first);
        if(create){panel.Children.Add(new TextBlock{Text="Confirm password"});panel.Children.Add(second);}
        panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Text="Exported game files and the original Project64 folder remain readable."});
        var ok=new Button{Content=create?"Encrypt and unlock":"Unlock",IsDefault=true,Margin=new Thickness(0,16,0,0),Padding=new Thickness(8)};
        panel.Children.Add(ok);
        ok.Click+=(_,_)=>{
            try{
                if(create && first.Password!=second.Password)throw new InvalidDataException("Passwords do not match.");
                privateLooks=PrivateLooks.Unlock(InstalledGame,first.Password,create);
                LooksButton.Content="Private textures on  ·  Lock";
                dialog.DialogResult=true;
            }catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Private textures",MessageBoxButton.OK,MessageBoxImage.Warning);}
            finally{first.Clear();second.Clear();}
        };
        dialog.Loaded+=(_,_)=>first.Focus();
        dialog.ShowDialog();first.Clear();second.Clear();
    }
}
