using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;

class Round {
    public string phase="";
    public int l,b,u,hp=2,foe=2,cap=2;
    public bool flip,bad,locked,cut,cuff,saw,duel=true,turn=true;
    public Dictionary<int,int> hints=new Dictionary<int,int>();
    public string[] items=new string[0],targets=new string[0],held=new string[0];
    public bool busy, tableV5, stealing;
    public int seat=-1,direction;
    public string counter="";
    public List<Rival> players=new List<Rival>();
    public static string ItemName(string name){
        switch(name){
            case "magnifying glass":case "magnifier":return "放大镜";
            case "handsaw":return "手锯";
            case "jammer":return "干扰器";
            case "handcuffs":return "手铐";
            case "inverter":return "逆转器";
            case "adrenaline":return "肾上腺素";
            case "cigarettes":return "香烟";
            case "beer":return "啤酒";
            case "burner phone":return "电话";
            case "indicator remote":return "遥控器";
            case "expired medicine":return "过期药";
            default:return name;
        }
    }
    public int N { get { return l+b+u; } }
    public Round Copy(){var s=(Round)MemberwiseClone(); s.hints=new Dictionary<int,int>(hints); return s;}
    public void Load(int live,int blank,int hidden){
        l=live;b=blank;u=hidden;bad=flip=false;hints.Clear();
    }
    public void Reveal(int pos,int k){
        if(pos<1||pos>N)return;
        if(k==0)hints.Remove(pos); else hints[pos]=flip&&pos==1?-k:k;
    }
    public double[] Odds(){
        if(bad||N==0)return null;
        int a=l-hints.Values.Count(x=>x==1), z=b-hints.Values.Count(x=>x==-1), n=N-hints.Count;
        if(a>n||z>n)return null;
        double lo,hi;
        if(hints.ContainsKey(1))lo=hi=hints[1]==1?1:0;
        else {lo=Math.Max(0,a)/(double)n;hi=1-Math.Max(0,z)/(double)n;}
        return flip?new[]{1-hi,1-lo}:new[]{lo,hi};
    }
    public void Event(char c){
        if(c=='?'){bad=true;return;}
        if(N==0)return;
        if(c=='F'){flip=!flip;return;}
        if(c=='l'||c=='b'){Reveal(1,c=='l'?1:-1);return;}
        var p=Odds();
        if(p==null||(c=='L'?p[1]==0:p[0]==1)){bad=true;return;}
        bool live=(c=='L')!=flip;
        if(live&&l>0)l--;else if(!live&&b>0)b--;else u--;
        hints=hints.Where(x=>x.Key>1).ToDictionary(x=>x.Key-1,x=>x.Value);
        flip=false;
    }
    public string Counts(){
        int a=l,d=b,t=u;
        var p=Odds();
        if(flip&&p!=null){
            if(p[0]==1){a++;if(d>0)d--;else t--;}
            else if(p[1]==0){d++;if(a>0)a--;else t--;}
            else return "反转前   实 "+l+"    空 "+b+"    未知 "+u;
        }
        return "实弹  "+a+"       空弹  "+d+(t>0?"       未知  "+t:"");
    }
    public static string P(double p){return (p*100).ToString("0.#")+"%";}
    public static string Range(double a,double b){return Math.Abs(a-b)<1e-8?P(a):P(a)+"–"+P(b);}
    static Dictionary<int,double> memo=new Dictionary<int,double>();
    static double Value(int a,int z){
        if(a==0)return 0;
        int key=a*100+z;
        if(memo.ContainsKey(key))return memo[key];
        double p=a/(double)(a+z),v=Value(a-1,z),w=z==0?0:(1-p)*Value(a,z-1);
        return memo[key]=Math.Max(p*(1-v)-w,w-p*(1+v));
    }
    public string Plan(out string why){
        var p=Odds();why="";counter="";
        if(bad||(N>0&&p==null))return "记录冲突，请校准";
        if(p==null)return phase=="deal"?"正在分发道具":"等待装填";
        if(phase=="spectator")return "旁观中";


        if(phase=="revive")return "等待复苏或结算";
        if(phase=="noseat")return "未识别本机座位";
        if(hp<=0||foe<=0||foe==999)return "等待血量同步";
        if(!turn){
            if(phase=="other")return "对方回合";
            if(phase=="legacy"||phase=="unknown"){
                var preview=Copy();preview.turn=true;
                return "预判 · "+preview.Plan(out why);
            }
            return "等待你的回合";
        }
        if(stealing&&!locked)return new Strategy().Plan(this,out why);
        if(!locked&&busy){
            why="等道具恢复可用后再行动";
            if(held.Contains("handsaw")&&p[0]==1&&foe>1&&!saw){
                why="确定实弹，等手锯可用再拿枪";
                return "待可用 · 手锯 → 打对方";
            }
            return "道具更新中";
        }
        if(players.Count==0&&duel&&hp>1&&foe>1&&!saw&&!cuff&&!flip&&hints.Count==0&&u==0&&N<=10&&p[0]<.5&&p[0]>0&&items.Length==0&&targets.Length==0){
            double hit=p[0],future=Value(l-1,b),keep=(1-hit)*Value(l,b-1);
            double attack=hit*(1-future)-keep,own=keep-hit*(1+future);
            why="本批净伤估计  打对方 "+attack.ToString("+0.00;-0.00;0")+"   打自己 "+own.ToString("+0.00;-0.00;0");
            return own>attack+.0001?"打自己":"打对方";
        }
        return new Strategy().Plan(this,out why);
    }
}
class Feed {
    public Round state=new Round();
    public bool phoneEnabled;
    DateTime grace;
    string[] previous=new string[0];
    public string id="",history="",mode="";
    public bool Read(int pid,string text){
        var f=text.Split('|');
        if(f.Length!=15||f[14]!="ok")return false;
        var counts=f[2].Split(',').Select(int.Parse).ToArray();
        if(counts.Length!=3||counts.Any(x=>x<0||x>99))return false;
        // Merge the locally visible phone observations with the public eject log.
        var tags=f[13].Split(',');
        phoneEnabled=tags.Contains("@phone");
        var log=f[3];
        foreach(string tag in tags.Where(v=>v.StartsWith("@")).Reverse()){
            int offset,hint;
            var parts=tag.Substring(1).Split(':');
            if(parts.Length!=2||!int.TryParse(parts[0],out offset)||!int.TryParse(parts[1],out hint)
               ||offset<0||offset>f[3].Length||hint< -10||hint>10||Math.Abs(hint)<2)continue;
            log=log.Insert(offset,"~"+(hint>0?"+":"-")+Math.Abs(hint).ToString("00"));
        }
        var key=pid+"-"+f[1];
        if(key!=id||!log.StartsWith(history,StringComparison.Ordinal)){
            state=new Round();state.Load(counts[0],counts[1],counts[2]);
            id=key;history="";previous=new string[0];grace=DateTime.MinValue;
        }
        for(int i=history.Length;i<log.Length;i++){
            if(log[i]!='~'){state.Event(log[i]);continue;}
            int pos;
            if(i+3>=log.Length||!int.TryParse(log.Substring(i+2,2),out pos))return false;
            if(pos>=2&&pos<=state.N)state.Reveal(pos,log[i+1]=='+'?1:-1);
            i+=3;
        }
        history=log;mode=f[0];
        state.hp=int.Parse(f[4]);state.foe=int.Parse(f[5]);state.cap=int.Parse(f[6]);
        state.turn=f[7]=="1";state.locked=f[8]=="1";state.cut=f[9]=="1";
        state.cuff=f[10]=="1";state.saw=f[11]=="1";state.duel=f[12]=="1";
        state.phase="";
        if(mode=="mp"){
            var tag=tags.FirstOrDefault(v=>v.StartsWith("@turn="));
            state.phase=tag==null?"legacy":tag.Substring(6);
            // Older bridges sent firing for the entire decision window and omitted items.
            if(state.phase=="firing"||(state.phase=="deal"&&state.N>0))
                state.phase=state.locked?"aim":state.turn?"mine":"unknown";
            if(state.phase=="unknown"&&state.hp==0)state.phase="noseat";
            if(state.locked&&(tag==null||state.phase=="aim"||state.phase=="mine"||state.phase=="controls")){
                state.turn=true;
                state.phase="aim";
            }
        }
        state.items=tags.Where(v=>v.Length>0&&!v.StartsWith("@")).ToArray();
        state.targets=tags.Where(v=>v.StartsWith("@take=")).Select(v=>v.Substring(6)).ToArray();
        state.held=tags.Where(v=>v.StartsWith("@held=")).Select(v=>v.Substring(6)).ToArray();
        state.seat=-1;state.direction=0;
        var order=tags.FirstOrDefault(t=>t.StartsWith("@order="));
        if(order!=null){
            var oo=order.Substring(7).Split(':');int local;
            if(oo.Length==2&&int.TryParse(oo[0],out local)&&local>=0&&local<4){
                state.seat=local;state.direction=oo[1]=="CW"?1:oo[1]=="CCW"?-1:0;
            }
        }
        state.stealing=tags.Contains("@stealing");
        state.tableV5=tags.Contains("@v5");
        state.players=tags.Where(v=>v.StartsWith("@rival=")).Select(Rival.Parse).Where(v=>v!=null).GroupBy(v=>v.seat).Select(g=>g.First()).OrderBy(v=>v.seat).ToList();
        state.busy=tags.Contains("@busy");
        if(mode=="mp"&&state.turn&&!state.locked){
            if(state.items.Length>0){
                previous=state.items;
                grace=DateTime.UtcNow.AddSeconds(2);
            }else if(!state.busy&&DateTime.UtcNow<grace&&previous.Length>0){
                state.busy=true;state.held=previous;
            }
        }else grace=DateTime.MinValue;
        return true;
    }
    public static string file(int pid){return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BuckshotCoach",pid+".txt");}
    public bool Poll(out bool running){
        running=false;
        foreach(var game in Process.GetProcessesByName("Buckshot Roulette"))using(game){
            running=true;
            try {
                string path=file(game.Id);
                if(!File.Exists(path)||File.GetLastWriteTimeUtc(path)<game.StartTime.ToUniversalTime()||(DateTime.UtcNow-File.GetLastWriteTimeUtc(path)).TotalSeconds>4)continue;
                for(int i=0;i<2;i++){
                    if(Read(game.Id,File.ReadAllText(path)))return true;
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}catch(FormatException){}catch(System.ComponentModel.Win32Exception){}
        }
        return false;
    }
}
class Coach:Form {
    Feed feed=new Feed();
    Round manual=new Round(),undo;
    bool connected,forceManual,expanded=true;
    string stamp="",undoStamp="";
    Round S {get{return connected&&!forceManual?feed.state:manual;}}
    bool Auto {get{return connected&&!forceManual;}}
    bool updating;
    Label autoSummary,warning;
    ToolTip tips=new ToolTip();
    CheckBox[] enemyTools;
    Font[] recommendationFonts=new Font[20];
    Label link,counts,live,blank,plan,why,detail,health,notice;
    Button toggle,mode;
    NumericUpDown[] num=new NumericUpDown[6];
    NumericUpDown pos;
    CheckBox[] tools;
    string[] ids={"magnifying glass","handsaw","handcuffs","beer","cigarettes","inverter","burner phone","jammer","adrenaline","expired medicine"};
    Timer clock=new Timer();
    Color mint=Color.FromArgb(104,226,194),muted=Color.FromArgb(170,191,202),gold=Color.FromArgb(255,181,116);
    Panel bar,fill;
    Font Face(float size,bool bold){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    Label L(string s,int x,int y,int w,int h,int px,Color color,bool bold=false){
        var a=new Label{Text=s,Left=x,Top=y,Width=w,Height=h,ForeColor=color,Font=Face(px,bold),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        Controls.Add(a);return a;
    }
    Button B(string s,int x,int y,int w,Action action){
        var a=new Button{Text=s,Left=x,Top=y,Width=w,Height=29,FlatStyle=FlatStyle.Flat,ForeColor=Color.WhiteSmoke,BackColor=Color.FromArgb(42,58,69),Font=Face(13,false),Cursor=Cursors.Hand};
        a.FlatAppearance.BorderSize=0;a.Click+=(o,e)=>{action();PaintData();}; Controls.Add(a);return a;
    }
    NumericUpDown Box(int x,int y,int min,int val){
        var a=new NumericUpDown{Left=x,Top=y,Width=56,Minimum=min,Maximum=99,Value=val,Font=Face(15,false),BorderStyle=BorderStyle.FixedSingle,BackColor=Color.FromArgb(40,54,65),ForeColor=Color.White};
        Controls.Add(a);return a;
    }
    void Change(Action<Round> f){
        undo=S.Copy();undoStamp=stamp;f(S);
    }
    void SyncEdits(){
        updating=true;
        int[] v={S.l,S.b,S.u,S.hp,S.foe,S.cap};
        for(int i=0;i<6;i++)num[i].Value=Math.Max(num[i].Minimum,Math.Min(99,v[i]));
        if(!Auto)for(int i=0;i<ids.Length;i++){tools[i].Checked=manual.items.Contains(ids[i]);enemyTools[i].Checked=manual.targets.Contains(ids[i]);}
        updating=false;
    }
    void Expand(bool b){
        expanded=b;ClientSize=new Size(374,b?(Auto?654:716):231);
        toggle.Text=b?"收起":"展开";
        var area=Screen.FromControl(this).WorkingArea;
        if(Bottom>area.Bottom)Top=Math.Max(area.Top,area.Bottom-Height);
    }
    public Coach(){
        AutoScaleMode=AutoScaleMode.None;Text="弹仓助手   ·   反击策略 5";TopMost=true;
        StartPosition=FormStartPosition.Manual;Location=new Point(24,50);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        BackColor=Color.FromArgb(17,26,34);ForeColor=Color.White;Font=Face(14,false);
        link=L("",16,9,280,24,13,mint,true);
        toggle=B("收起",295,8,63,()=>Expand(!expanded));
        counts=L("",15,38,342,30,19,Color.White,true);
        live=L("",15,68,175,27,17,gold,true);blank=L("",192,68,170,27,17,mint,true);
        bar=new Panel{Left=16,Top=101,Width=342,Height=5,BackColor=mint};
        fill=new Panel{Dock=DockStyle.Left,Width=0,BackColor=gold};bar.Controls.Add(fill);Controls.Add(bar);
        plan=L("",15,114,346,32,19,Color.White,true);
        why=L("",16,146,345,23,13,muted);
        detail=L("",16,171,345,24,13,muted);
        warning=L("",16,195,345,25,13,gold,true);
        L("剩余弹药",16,232,85,24,14,mint,true);
        mode=B("",208,230,150,()=>{forceManual=!forceManual;Poll();});
        for(int i=0;i<3;i++){
            int x=16+i*116;
            L(new[]{"实弹","空弹","未知"}[i],x,269,44,25,14,muted);
            num[i]=Box(x+44,269,0,0);
        }
        B("装填 / 校准",16,304,104,()=>Change(s=>s.Load((int)num[0].Value,(int)num[1].Value,(int)num[2].Value)));
        B("退实弹",126,304,77,()=>Change(s=>s.Event('L')));
        B("退空弹",209,304,77,()=>Change(s=>s.Event('B')));
        B("撤销",292,304,66,()=>{if(undo!=null&&undoStamp==stamp){if(Auto)feed.state=undo;else manual=undo;undo=null;SyncEdits();}});
        L("第",16,345,22,24,14,muted);pos=Box(38,345,1,1);
        L("发",99,345,22,24,14,muted);
        B("标实",123,343,54,()=>Change(s=>s.Reveal((int)pos.Value,1)));
        B("标空",183,343,54,()=>Change(s=>s.Reveal((int)pos.Value,-1)));
        B("清标",243,343,54,()=>Change(s=>s.Reveal((int)pos.Value,0)));
        B("反转",303,343,55,()=>Change(s=>s.Event('F')));
        health=L("",16,382,344,24,14,mint,true);
        for(int i=3;i<6;i++){
            int x=16+(i-3)*116;
            L(new[]{"我方","对方","上限"}[i-3],x,414,44,25,14,muted);
            num[i]=Box(x+44,414,1,2);
            num[i].ValueChanged+=(o,e)=>ManualItems();
        }
        tools=new CheckBox[ids.Length];enemyTools=new CheckBox[ids.Length];
        for(int row=0;row<2;row++)for(int i=0;i<ids.Length;i++){
            var t=new CheckBox{Text=Round.ItemName(ids[i]),Left=16+i%4*87,Top=445+i/4*24+row*98,Width=86,Height=24,Font=Face(12,false),FlatStyle=FlatStyle.Flat};
            (row==0?tools:enemyTools)[i]=t;t.CheckedChanged+=(o,e)=>ManualItems();Controls.Add(t);
        }
        L("对方桌面",16,518,180,23,13,gold,true).Name="enemyHead";
        autoSummary=L("",16,446,344,132,13,muted);
        notice=L("",16,Auto?582:644,345,26,12,muted);
        notice.Name="bottom";
        B("复制 Steam 启动选项",16,676,176,()=>{
            string path=Path.Combine(Application.StartupPath,"bridge.gd").Replace('\\','/');
            try{Clipboard.SetText("--script \""+path+"\"");MessageBox.Show(this,"已复制。粘贴到 Steam → 恶魔轮盘 → 属性 → 通用 → 启动选项。\n保留已有参数，用空格分隔。下次启动游戏生效。","自动同步");}
            catch(Exception){MessageBox.Show(this,"剪贴板不可用，详见使用说明。");}
        });
        B("取消置顶",201,676,157,()=>{TopMost=!TopMost;foreach(var btn in Controls.OfType<Button>())if(btn.Left==201)btn.Text=TopMost?"取消置顶":"窗口置顶";});
        Poll();Expand(!Auto);
        clock.Interval=350;clock.Tick+=(o,e)=>Poll();clock.Start();
    }
    void ManualItems(){
        if(updating||Auto||tools==null||num[5]==null)return;
        manual.hp=(int)num[3].Value;manual.foe=(int)num[4].Value;manual.cap=(int)num[5].Value;
        manual.items=ids.Where((v,i)=>tools[i].Checked).ToArray();
        manual.targets=ids.Where((v,i)=>enemyTools[i].Checked).ToArray();
        manual.players=new List<Rival>{new Rival{seat=-1,hp=manual.foe,bag=manual.targets.Select(Strategy.Key).ToList()}};
        PaintData();
    }
    string TurnTitle(){
        if(S.N==0)return S.phase=="deal"?"联机 · 分发道具":"联机 · 等待装填";
        if(S.turn)return S.locked?"联机 · 选择目标":"联机 · 你的回合";
        switch(S.phase){
            case "other":return "联机 · 对方回合";
            case "legacy":return "联机 · 旧版同步，仅预判";
            case "unknown":return "联机 · 回合待确认";
            default:return "联机";
        }
    }
    public void Poll(){
        bool running;
        connected=feed.Poll(out running);
        if(expanded&&ClientSize.Height!=(Auto?654:716))Expand(true);
        string next=Auto?feed.id+":"+feed.history:"manual";
        if(next!=stamp){
            stamp=next;undo=null;SyncEdits();

        }
        link.Text=Auto?"●  自动同步   /   "+(feed.mode=="mp"?TurnTitle():feed.mode=="solo"?"单人":"游戏菜单"):
            "●  手动记录   /   "+(forceManual?"已暂停同步":running?"游戏未连接":"未检测到游戏");
        link.ForeColor=Auto?mint:gold;
        mode.Text=forceManual?"恢复自动检测":"切换为手动记录";
        PaintData();
    }
    void PaintData(){
        var s=S;var p=s.Odds();
        counts.Text=s.Counts();
        live.Text="实  "+(p==null?"—":Round.Range(p[0],p[1]));
        blank.Text="空  "+(p==null?"—":Round.Range(1-p[1],1-p[0]));
        bar.BackColor=p==null||Math.Abs(p[1]-p[0])>.00001?Color.FromArgb(60,73,84):mint;
        fill.Width=p==null?0:(int)Math.Round(342*p[0]);
        string reason;var line=s.Plan(out reason);
        warning.Text=s.counter;
        if(Auto&&!s.tableV5&&feed.mode!="menu")warning.Text="旧版同步 · 重开游戏后启用分座反击分析";
        if(plan.Text!=line){
            tips.SetToolTip(plan,line);
            plan.Text=line;
            int px=19;
            while(px>=12){
                if(recommendationFonts[px]==null)recommendationFonts[px]=Face(px,true);
                if(TextRenderer.MeasureText(line,recommendationFonts[px]).Width<=plan.Width||px==12)break;
                px--;
            }
            plan.Font=recommendationFonts[px];
        }
        why.Text=reason!=""?reason:s.bad||s.N>0&&p==null?"请在展开面板校准剩余数":s.N>0?"观察中":Auto?"等待公开托盘":"输入实弹和空弹数量，点击装填";
        var hints=String.Join("  ",s.hints.OrderBy(x=>x.Key).Select(x=>"第"+x.Key+"发"+(x.Value*(s.flip&&x.Key==1?-1:1)==1?"实":"空")));
        detail.Text=(s.hp>0&&s.foe>0&&s.foe<999?"我方 "+s.hp+(s.players.Count>1?"   最低 ":"   对方 ")+s.foe+"    ":"")+(s.flip?"已反转  ":"")+hints;
        health.Text=Auto&&s.players.Count>1&&s.seat>=0?"我方 "+(s.seat+1)+"号  ·  "+(s.direction==1?"顺时针":"逆时针")+"  ·  对方栏显示最低血量":Auto?"自动获取血量和可用道具":"手动设置血量和可用道具";
        for(int i=3;i<6;i++){
            num[i].Enabled=!Auto;
            if(Auto)num[i].Value=Math.Max(1,Math.Min(99,i==3?s.hp:i==4?s.foe:s.cap));
        }
        autoSummary.Visible=Auto;
        for(int i=0;i<ids.Length;i++)tools[i].Visible=enemyTools[i].Visible=!Auto;
        Controls["enemyHead"].Visible=!Auto;
        notice.Top=Auto?582:644;
        foreach(var button in Controls.OfType<Button>())if(button.Top>=610)button.Top=Auto?615:676;
        if(Auto){
            var names=(s.busy?s.held:s.items).Select(Round.ItemName).GroupBy(x=>x).Select(g=>g.Key+(g.Count()>1?"×"+g.Count():""));
            string row=String.Join("  ",names);
            if(s.stealing)row="选择要偷取的道具";
            else if(s.busy)row="更新中  "+row;
            if(s.players.Count>0){
                row="我方  "+(row!=""?row:s.locked?"已拿枪":"暂无可用道具");
                foreach(var rival in s.players){
                    var stock=String.Join(" ",rival.bag.GroupBy(x=>x).Select(g=>Round.ItemName(g.Key)+(g.Count()>1?"×"+g.Count():"")));
                    row+="\n"+rival.Name+" "+rival.hp+"血 "+(rival.blocked?"已控 ":"")+(stock==""?"暂无可见道具":stock);
                }
                if(autoSummary.Text!=row)tips.SetToolTip(autoSummary,row);
            }else if(s.targets.Length>0)row+="\n对方桌上  "+String.Join("  ",s.targets.Select(Round.ItemName).Distinct());
            autoSummary.Text=row!=""?row:s.locked?"已拿枪，道具已锁定":"当前未检测到可用道具";
        }
        notice.Text=Auto&&s.players.Count>1?"座位按桌面编号，悬停道具栏查看完整名单":Auto&&S.phase=="legacy"?"重开游戏加载新版同步，旧版可识别持枪状态":Auto?(feed.phoneEnabled?"手机提示自动记录 · 漏记可手动标记":"旧版同步脚本 · 下次重开游戏后启用手机识别"):"手动模式需自行记退弹。第 1 发指当前发。";
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Contains("--check")){
            using(var app=new Coach()){
                app.Expand(true);app.Show();app.Poll();
                File.WriteAllLines(Path.Combine(Application.StartupPath,"check.txt"),new[]{app.link.Text,app.counts.Text,app.live.Text,app.blank.Text,app.plan.Text,app.detail.Text});
                using(var image=new Bitmap(app.Width,app.Height)){app.DrawToBitmap(image,new Rectangle(0,0,app.Width,app.Height));image.Save(Path.Combine(Application.StartupPath,"panel.png"));}
            }
            return;
        }
        Application.Run(new Coach());
    }
}