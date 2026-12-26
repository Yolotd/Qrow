using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Quota {
internal sealed partial class Popup {
    bool automaticUpdates=>membership.Official;
    bool checkingUpdate;
    long updateDue,manualDue,cleanupDue=Readers.Now+25;
    string lastNotice="",updateMessage="";
    ReleaseInfo available;
    bool RequiredUpdate=>membership.InPlace&&available!=null;
    CancellationTokenSource download;
    object UpdateState()=>new{
        version=Updates.Display,tag=available?.Tag??"",notes=available?.Notes??"",
        required=RequiredUpdate,manual=membership.Official&&!membership.InPlace,checking=checkingUpdate,downloading=download!=null,message=updateMessage
    };
    void SendUpdate(){if(!closing)Send(new{kind="update",update=UpdateState()});}
    void CheckAutomaticUpdate(){
        if(Host.Check||!ready||closing||!membership.Official)return;
        if(download==null&&Readers.Now>=cleanupDue){
            cleanupDue=Readers.Now+3600;
            _=Task.Run(()=>Updates.PruneDownloads(LocalData.Folder));
        }
        if(automaticUpdates&&Readers.Now>=updateDue)CheckUpdate(false);
    }
    async void CheckUpdate(bool manual){
        if(Host.Check||closing||checkingUpdate||download!=null||!membership.Official)return;
        if(Readers.Now<manualDue){if(manual)SendUpdate();return;}
        checkingUpdate=true;
        updateDue=Readers.Now+3600;manualDue=Readers.Now+60;
        updateMessage="";SendUpdate();
        try{
            var result=await Task.Run(()=>Updates.Check());
            if(closing||(!automaticUpdates&&!manual))return;
            if(result==null){if(available==null)updateMessage="已是最新版本";return;}
            if(available!=null&&Updates.ParseTag(result.Tag)<Updates.ParseTag(available.Tag))return;
            available=result;
            try{LocalData.Write(LocalData.Folder,"required-update",result.Record);}catch{updateMessage="本次偏好未保存";}
            if(RequiredUpdate){
                activeLogin?.Cancel();
                stripForm.Hide();stripReady=false;
            }
            Sync();
            if(!manual&&lastNotice!=result.Tag){
                lastNotice=result.Tag;
                tray.ShowBalloonTip(6000,"Qrow "+Updates.ParseTag(result.Tag).ToString(3),Locale.T("有新版本，点击查看更新内容"),ToolTipIcon.Info);
            }
        }catch(WebException ex){
            using(var response=ex.Response as HttpWebResponse){
                if(response?.StatusCode==HttpStatusCode.NotFound)updateMessage="暂无发布版本";
                else if((int?)response?.StatusCode==429||response?.StatusCode==HttpStatusCode.Forbidden){
                    updateMessage="请稍后重试";manualDue=updateDue;
                }else updateMessage="检查失败";
            }
        }catch(InvalidDataException){updateMessage="发布包不可用";}
        catch{updateMessage="检查失败";}
        finally{checkingUpdate=false;SendUpdate();}
    }
    void ViewUpdate(){
        if(available==null||closing||authorizing)return;
        OpenPanel();Send(new{kind="showUpdate",update=UpdateState()});
    }
    async void InstallUpdate(string tag){
        var info=available;
        if(Host.Check||closing||authorizing||!membership.Official||info==null||info.Tag!=tag||checkingUpdate||download!=null||Updates.Restore(info.Record)==null)return;
        if(!membership.InPlace){
            // Use the verified tag. A portable copy must never update a different installation.
            try{Process.Start("https://github.com/Yolotd/Qrow/releases/tag/"+info.Tag);}
            catch{updateMessage="更新失败，请重试";SendUpdate();}
            return;
        }
        string file=null;
        bool accepted=false;
        download=new CancellationTokenSource();
        updateMessage="正在下载";SendUpdate();
        try{
            var token=download.Token;
            file=await Task.Run(()=>Updates.Download(info,token));
            if(closing||token.IsCancellationRequested)return;
            using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                Updates.Verify(info,locked);Updates.VerifyInstaller(info,file);
                updateMessage="正在安装";SendUpdate();
                using(var current=Process.GetCurrentProcess()){
                    var pid=current.Id.ToString(CultureInfo.InvariantCulture);
                    var stamp=current.StartTime.ToUniversalTime().ToFileTimeUtc().ToString(CultureInfo.InvariantCulture);
                    var name=@"Local\Qrow_UpdateReady_"+pid+"_"+stamp;
                    using(var signal=new EventWaitHandle(false,EventResetMode.ManualReset,name,out bool created)){
                        if(!created)throw new IOException();
                        var start=new ProcessStartInfo(file,"--update-from "+pid+" "+stamp){
                            UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)
                        };
                        Readers.FilterEnvironment(start);
                        using(var installer=Process.Start(start)){
                            for(int n=0;n<300&&!closing;n++){
                                if(signal.WaitOne(0)){accepted=true;Close();return;}
                                if(installer.HasExited)break;
                                await Task.Delay(100);
                            }
                        }
                    }
                }
            }
            updateMessage="无法启动更新，请使用安装版";
        }catch(InvalidDataException){updateMessage="安装包校验失败";}
        catch{updateMessage=download.IsCancellationRequested?"已取消":"更新失败，请重试";}
        finally{
            if(file!=null&&!accepted)try{File.Delete(file);}catch{}
            download.Dispose();download=null;SendUpdate();
        }
    }
}
}
