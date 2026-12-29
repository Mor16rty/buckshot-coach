using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.IO;
class Check {
    static int fails;
    static Round State(string mine,string others,int hp=2,int enemy=3,string shells="2,2,0",string events="",bool locked=false){
        Feed f=new Feed();
        bool multi=others.Contains("@order=");
        bool mp=!others.Contains("@rival=-1");
        string row=(mp?"mp":"solo")+"|41|"+shells+"|"+events+"|"+hp+"|"+enemy+"|4|1|"+(locked?1:0)+"|0|0|0|"+(multi?0:1)+"|"+mine+",@v5,@phone,@turn=mine,"+others+"|ok";
        if(!f.Read(1,row))throw new Exception();
        return f.state;
    }
    static void Test(string label,Round s,string contains,string notice=""){
        string why;var a=s.Plan(out why);
        bool good=a.Contains(contains)&&s.counter.Contains(notice)&&a==s.Plan(out why);
        if(!good)fails++;
        Console.WriteLine((good?"PASS ":"FAIL ")+label+" "+a+" / "+s.counter);
    }
    [STAThread]static int Main(){
        string dealer="@rival=-1:3:0:", pvp="@rival=1:3:0:", table="@order=0:CW,@rival=1:3:0:handsaw;magnifier;inverter,@rival=3:4:0:beer";
        Test("solo visible",State("",dealer+"handsaw;handcuffs;magnifying glass"),"打对方","手铐");
        Test("control",State("adrenaline",dealer+"handcuffs;handsaw"),"偷手铐","限制");
        Test("heal",State("adrenaline",dealer+"cigarettes"),"偷香烟");
        Test("combo",State("adrenaline,adrenaline",dealer+"handcuffs;handsaw",3,3,"2,1,0","l"),"偷手铐 → 肾上腺素偷手锯");
        Test("steal saw",State("adrenaline",dealer+"handsaw",2,3,"1,2,0","l"),"偷手锯");
        Test("steal exposure",State("inverter",pvp+"adrenaline",2,3,"2,1,0","l"),"打对方","偷逆转器");
        Test("deny known live",State("beer",dealer+"handsaw",1,3,"2,0,0"),"啤酒");
        Test("phone + beer",State("beer",dealer+",@0:2",2,3,"2,2,0"),"啤酒");
        Test("no premature saw",State("handsaw,magnifying glass",dealer+"handcuffs"),"放大镜");
        Test("safe",State("handsaw",pvp+"jammer",2,3,"1,2,0","b"),"打自己");
        Test("multiplayer remote",State("indicator remote",table),"遥控器");
        Test("multiplayer jammer",State("jammer",table),"干扰器控2号");
        Test("locked",State("jammer,adrenaline",table,3,3,"1,1,0","l",true),"打2号","手锯");
        Test("per-seat",State("adrenaline",table,2,3,"2,1,0","l"),"偷2号手锯");
        Test("kill",State("handsaw",table.Replace("3:4:0","3:2:0"),3,2,"2,2,0","l"),"手锯 → 打4号","2号");
        Test("skip jammed",State("",table.Replace("1:3:0","1:3:1")),"打4号","4号");
        Test("med",State("expired medicine",dealer+"handsaw;handcuffs",1,3,"3,0,0"),"过期药");
        Test("hidden",State("",pvp+"handsaw",1,3,"1,0,2"),"打对方");
        Test("stealing",State("@stealing,@busy",dealer+"handcuffs;handsaw"),"偷手铐");
        Test("theft lethal",State("@stealing,@busy",pvp.Replace(":3:",":2:")+"handsaw;jammer",1,2,"2,1,0","l"),"偷手锯");
        Test("lethal saw denial",State("adrenaline",dealer+"handsaw;inverter;cigarettes",2,3,"2,1,0","l"),"偷手锯");
        Test("order reverse",State("",table.Replace("CW","CCW"),2,3,"2,2,0","l"),"打2号","4号");
        Test("separate players",State("",table,2,3,"2,2,0","l"),"打2号","2号");
        var rng=new Random(734);
        string[] kit={"jammer","handsaw","adrenaline","magnifier","beer","cigarettes","burner phone","inverter","expired medicine","indicator remote"};
        Func<string,string> draw=sep=>String.Join(sep,Enumerable.Range(0,rng.Next(9)).Select(i=>kit[rng.Next(kit.Length)]));
        for(int i=0;i<12000;i++){
            int l=rng.Next(6),b=rng.Next(6);
            if(l+b==0)b++;
            string it=draw(",");
            var s=State(it,i%2==0?pvp+draw(";"):table,1+rng.Next(4),3,l+","+b+",0","",i%7==0);
            string why;string a=s.Plan(out why);
            if(a.Split(new[]{"肾上腺素"},StringSplitOptions.None).Length-1>it.Split(',').Count(x=>x=="adrenaline")||s.locked&&a.Contains("→")||l==0&&a.Contains("打")&&!a.Contains("自己")&&!a.Contains("逆转")){Console.WriteLine("FAIL "+it+" "+a);return 2;}
        }
        Console.WriteLine("Random 12000 passed");
        using(var form=new Coach()){
            form.Opacity=0;form.Show();
            var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var type=typeof(Coach);
            type.GetField("connected",flags).SetValue(form,true);
            var f=(Feed)type.GetField("feed",flags).GetValue(form);
            f.mode="mp";f.state=State("jammer,handsaw,adrenaline,beer",table+",@rival=2:3:0:cigarettes;inverter;adrenaline",2,3,"3,2,0","l");
            type.GetMethod("Expand",flags).Invoke(form,new object[]{true});
            type.GetMethod("PaintData",flags).Invoke(form,null);
            using(var bmp=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));bmp.Save(Path.Combine(Application.StartupPath,"test-ui.png"));
            }
        }
        return fails;
    }
}