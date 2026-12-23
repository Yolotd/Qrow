using System;
using System.Collections.Generic;
using System.Globalization;

namespace Quota {
internal static partial class Locale {
    static readonly Dictionary<string,string[]> text=new Dictionary<string,string[]>();
    static readonly string[] codes={"zh-Hans","zh-Hant","en","ja","ko"};
    static int index;
    static partial void AddSetup();
    static partial void AddDialog();
    static void Add(string source,params string[] translations){
        if(translations.Length!=4)throw new ArgumentException(source);
        text[source]=translations;
    }
    static Locale(){
        Add("AI 额度","AI 額度","AI usage","AI 利用量","AI 사용량");
        Add("积分","積分","credits","ポイント","포인트");
        Add("有新版本，点击查看更新内容","有新版本，點選查看更新內容","Update available. Click for details.","更新があります。クリックして詳細を表示します。","새 버전이 있습니다. 클릭하여 변경 사항을 확인하세요.");
        Add("部分账号偏好不可用","部分帳號偏好無法使用","Some account settings failed to load","一部の設定を読み込めません","일부 계정 설정을 읽을 수 없음");
        Add("账号偏好不可用","帳號偏好無法使用","Account settings unavailable","アカウント設定を利用できません","계정 설정을 사용할 수 없음");
        Add("未能读取本机偏好","無法讀取本機偏好","Settings unavailable","設定を読み込めません","설정을 읽을 수 없음");
        Add("本次偏好未保存","本次偏好未儲存","Settings not saved","設定を保存できません","설정이 저장되지 않음");
        Add("Qrow 已在运行，可点击任务栏图标查看。","Qrow 已在執行，請點選工作列圖示。","Qrow is running. Click its taskbar icon.","Qrow は起動中です。タスクバーのアイコンをクリックしてください。","Qrow가 실행 중입니다. 작업 표시줄 아이콘을 클릭하세요.");
        Add("需要 Microsoft Edge WebView2 运行时。打开微软安装页面？","需要 Microsoft Edge WebView2。開啟微軟安裝頁面？","WebView2 is required. Open the Microsoft download page?","WebView2 が必要です。Microsoft のダウンロードページを開きますか？","WebView2가 필요합니다. Microsoft 다운로드 페이지를 여시겠습니까?");
        Add("启动失败，请确认已完整安装 Qrow并安装 WebView2。","啟動失敗，請檢查 Qrow 和 WebView2。","Startup failed. Check Qrow and WebView2.","Qrow と WebView2 のインストールを確認してください。","Qrow 및 WebView2 설치를 확인하세요.");
        Add("额度面板启动失败，请检查 WebView2 运行时。","無法開啟額度面板，請檢查 WebView2。","Could not open the panel. Check WebView2.","パネルを開けません。WebView2 を確認してください。","패널을 열 수 없습니다. WebView2를 확인하세요.");
        Add("开机自启","開機自啟","Start with Windows","ログイン時に起動","Windows 시작 시 실행");
        Add("未能更改开机自启","無法變更開機自啟","Could not change startup settings","自動起動を変更できません","자동 시작 설정을 변경할 수 없습니다");
        Add("任务栏显示","工作列顯示","Show on taskbar","タスクバーに表示","작업 표시줄에 표시");
        Add("深色模式","深色模式","Dark mode","ダークモード","다크 모드");
        Add("设置","設定","Settings","設定","설정");
        AddSetup();AddDialog();Use("auto");
    }
    internal static string SystemCode=>Resolve(CultureInfo.CurrentUICulture.Name);
    internal static string Resolve(string name){
        name=(name??"").ToLowerInvariant();
        if(name.StartsWith("zh"))return name.Contains("hant")||name.EndsWith("-tw")||name.EndsWith("-hk")||name.EndsWith("-mo")?"zh-Hant":"zh-Hans";
        if(name.StartsWith("ja"))return "ja";
        if(name.StartsWith("ko"))return "ko";
        return "en";
    }
    internal static string Code=>codes[index];
    internal static bool Use(string value){
        int next=Array.IndexOf(codes,value=="auto"?SystemCode:value);
        if(next<0)return false;
        index=next;return true;
    }
    internal static string T(string value){
        int i=index;
        return i!=0&&value!=null&&text.TryGetValue(value,out var translations)?translations[i-1]:value;
    }
}
}
