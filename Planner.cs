using System;
using System.Linq;
using System.Collections.Generic;

class Strategy {
    const string Saw="handsaw",Cuff="handcuffs",Jam="jammer",Glass="magnifier",Inv="inverter",Beer="beer",Smoke="cigarettes",Med="expired medicine",Phone="burner phone",Needle="adrenaline";
    public static string Key(string id){return id=="magnifying glass"?Glass:id;}
    Round s;
    List<Rival> rivals;
    List<string> bag,steps=new List<string>();
    Rival target;
    bool multi,skip,blade;
    string why="",aim;
    int direction;
    int Needles {get{return bag.Count(x=>x==Needle);}}
    Rival Source(string id){
        if(Needles==0||id==Needle)return null;
        return rivals.Where(x=>x.Has(id)).OrderByDescending(x=>Threat(x)).FirstOrDefault();
    }
    bool Have(string id){return bag.Contains(id)||Source(id)!=null;}
    void Use(string id,bool preferEnemy=false,string suffix=""){
        Rival from=Source(id);
        if(from!=null&&(preferEnemy||!bag.Contains(id))){
            bag.Remove(Needle);from.bag.Remove(id);
            steps.Add("肾上腺素偷"+(multi?from.Name:"")+Round.ItemName(id)+suffix);
        }else{
            if(!bag.Remove(id))throw new InvalidOperationException("Missing "+id);
            steps.Add(Round.ItemName(id)+suffix);
        }
        if(id==Smoke)s.hp=Math.Min(s.cap,s.hp+1);
        if(id==Saw)blade=true;
        if(id==Inv)s.flip=!s.flip;
    }
    // Model one opponent at a time. Only remaining local items can be stolen.
    List<string> Reply(Rival x,out string theft){
        var kit=new List<string>(x.bag);theft="";
        var left=new List<string>(bag);
        foreach(var needle in x.bag.Where(i=>i==Needle)){
            foreach(string id in new[]{Cuff,Jam,Saw,Glass,Inv,Smoke,Beer,Phone}){
                if(!left.Contains(id)||kit.Contains(id))continue;
                if((id==Jam||id==Cuff)&&s.N<3)continue;
                kit.Add(id);left.Remove(id);
                if(theft=="")theft=Round.ItemName(id);
                break;
            }
        }
        return kit;
    }
    int Threat(Rival x){
        if(x.blocked)return 0;
        string theft;var kit=Reply(x,out theft);
        bool control=kit.Contains(Jam)||kit.Contains(Cuff);
        int score=1+(kit.Contains(Saw)?5:0)+(control&&s.N>2?6:0)+(kit.Contains(Glass)?3:0)
            +(kit.Contains(Inv)?2:0)+(kit.Contains(Glass)&&kit.Contains(Inv)?4:0)
            +(kit.Contains(Smoke)?2:0)+(kit.Contains(Phone)||kit.Contains(Beer)?1:0);
        return score;
    }
    Rival Next(int dir){
        if(!multi||s.seat<0||dir==0||rivals.Any(x=>x.seat<0||x.seat>3))return null;
        return rivals.Where(x=>!x.blocked).OrderBy(x=>((x.seat-s.seat)*dir+4)%4).FirstOrDefault();
    }
    Rival MainThreat(){return Next(direction)??rivals.Where(x=>!x.blocked).OrderByDescending(Threat).FirstOrDefault();}
    string Warning(){
        if(s.N<=1)return "本批最后一发，下一批需重新判断";
        if(skip)return "已限制对方，下次行动仍需重新验弹";
        var x=MainThreat();
        if(x==null)return multi?"注意下一位未被干扰的玩家":"对方本次行动受限";
        string theft;var kit=Reply(x,out theft);
        var parts=new List<string>();
        if(theft!="")parts.Add("偷"+theft);
        if(kit.Contains(Cuff)&&s.N>=3&&theft!="手铐")parts.Add("手铐");
        if(kit.Contains(Jam)&&s.N>=3&&theft!="干扰器")parts.Add("干扰器");
        if(kit.Contains(Glass)&&theft!="放大镜")parts.Add("验弹");
        else if(kit.Contains(Phone)&&s.N>3&&theft!="电话")parts.Add("电话");
        if(kit.Contains(Inv)&&theft!="逆转器")parts.Add("逆转");
        if(kit.Contains(Saw)&&theft!="手锯")parts.Add("手锯");
        if(kit.Contains(Smoke)&&theft!="香烟"&&(x.hp<s.cap||x==target))parts.Add("回血");
        if(parts.Count==0&&kit.Contains(Beer))parts.Add("退弹");
        if(parts.Count==0&&kit.Contains(Med))parts.Add("用药");
        if(parts.Count==0&&kit.Contains("indicator remote"))parts.Add("改变顺序");
        if(parts.Count==0&&x.bag.Contains(Needle)&&bag.Any(i=>i!=Needle))return "对方有肾上腺素，留意可被偷走的道具";
        if(parts.Count==0)return s.hints.ContainsKey(2)&&s.hints[2]==1?"注意，下一发已知为实弹":"留意交出回合后的剩余实弹";
        return (multi?x.Name:"对方")+"可能"+String.Join(" → ",parts.Take(4));
    }
    string Finish(string reason,string action=null){
        why=reason;
        if(action!=null)steps.Add(action);
        if(action==aim&&s.Odds()[0]==1&&target.hp<=(blade?2:1)){
            if(!multi){notice="确定可结束对决";return String.Join(" → ",steps);}
            target.blocked=true;
        }
        notice=action=="打自己"&&s.Odds()[1]==0?"空弹保留行动权":Warning();
        return String.Join(" → ",steps);
    }
    string notice="";
    public string Plan(Round state,out string reason){
        s=state.Copy();
        bag=new List<string>((s.locked?s.held:s.items).Select(Key));
        rivals=s.players.Select(x=>x.Clone()).ToList();
        if(rivals.Count==0)rivals.Add(new Rival{hp=s.foe,seat=-1,bag=s.targets.Select(Key).ToList()});
        multi=rivals.Count>1;direction=s.direction;
        skip=s.duel&&(s.cuff||rivals[0].blocked);blade=s.saw;
        var line=Choose();
        state.counter=notice;
        reason=why;
        return line;
    }
    string PickStolen(double[] p){
        string[] choices={Cuff,Jam,Saw,Glass,Smoke,Inv,Beer,Phone,Med,"indicator remote"};
        int best=-1;
        Rival owner=null;
        string choice="";
        foreach(var x in rivals)foreach(var id in choices){
            if(!x.Has(id))continue;
            int value=0;
            bool hit=p[0]==1, blank=p[1]==0;
            if(id==Saw&&!blade&&target.hp>1)value=hit&&target.hp==2?180:hit?88:blank?2:45;
            if(id==Inv)value=blank?150:p[1]<.5?70:0;
            if(id==Cuff||id==Jam)value=skip||s.N<2?0:95;
            if(id==Smoke)value=s.cut?0:s.hp<s.cap?(s.hp==1?100:83):32;
            if(id==Glass&&!hit&&!blank)value=92;
            if(id==Phone&&s.N>=3)value=40;
            if(id==Beer)value=!hit&&!blank?42:10;
            if(id==Med&&s.hp>1&&s.hp+2<=s.cap&&!s.cut)value=35;
            if(id=="indicator remote"&&multi)value=12;
            value+=Threat(x)+(x==Next(direction)?4:0);
            if(value>best){best=value;owner=x;choice=id;}
        }
        if(owner==null)return Finish("等待可见的对方道具","选择偷取目标");
        owner.bag.Remove(choice);
        if(choice==Cuff||choice==Jam)skip=s.duel;
        return Finish("偷来的道具会立即使用，之后重新计算","偷"+(multi?owner.Name:"")+Round.ItemName(choice));
    }
    string Choose(){
        var p=s.Odds();
        bool safe=p[1]==0,sure=p[0]==1,unknown=!safe&&!sure;
        bool sawReady=blade||(!s.locked&&Have(Saw));
        target=rivals.OrderByDescending(x=>x.hp<=(sawReady?2:1)).ThenByDescending(x=>Threat(x)+(x==Next(direction)?4:0)).ThenBy(x=>x.hp).First();
        aim=multi?"打"+target.Name:"打对方";
        int enemy=target.hp;
        if(s.stealing&&!s.locked)return PickStolen(p);
        if(!s.locked){
            if(safe&&Have(Inv)&&(enemy==1||enemy==2&&sawReady||skip||s.N==1)){
                // Keep the only syringe for the saw if the inverter is local.
                Use(Inv);safe=false;sure=true;p=s.Odds();
            }
            if(safe)return Finish("确定空弹，保留行动权","打自己");
            if(sure&&(enemy==1||enemy==2&&(blade||Have(Saw)))){
                if(enemy==2&&!blade)Use(Saw);
                return Finish(enemy==1?"对方仅 1 血，无需额外伤害":"确定实弹，双倍伤害可击倒目标",aim);
            }
            string ctrl=Have(Cuff)?Cuff:Jam;
            bool control=!skip&&s.N>1&&Have(ctrl)&&MainThreat()!=null;
            bool reserve=control&&!bag.Contains(ctrl)&&Needles==1;
            if(unknown&&Have(Glass)&&(!reserve||bag.Contains(Glass)||bag.Contains(Inv)||Needles>1)){
                Use(Glass,Source(Glass)!=null&&(s.players.Count==0||!reserve&&!bag.Contains(Glass)));
                return Finish("验弹后重算，实弹接手锯，空弹保留回合");
            }
            if(unknown&&s.N>=3&&Have(Phone)&&s.hints.Count==0&&(bag.Contains(Phone)||!reserve&&Source(Saw)==null&&Source(Smoke)==null)){
                Use(Phone);return Finish("先读取本人手机提示，再决定是否上铐");
            }
            if(unknown&&p[1]<.5&&Have(Inv)&&(!reserve||bag.Contains(Inv))){
                Use(Inv);p=s.Odds();
            }
            if(unknown&&Have(Beer)&&s.hints.ContainsKey(2)&&s.hints[2]==1&&p[1]<.7&&!blade){
                Use(Beer);return Finish("退弹后下一发为已知实弹");
            }
            if(unknown&&control&&bag.Contains(Beer)&&s.hints.ContainsKey(3)&&s.hints[3]==1&&p[1]<.6&&!s.flip){
                Use(Beer);return Finish("把已知实弹移到连续两次行动内");
            }
            var danger=MainThreat();
            bool sawThreat=danger!=null&&danger.Has(Saw);
            bool needHeal=s.hp<s.cap&&!s.cut;
            bool saveSaw=sure&&enemy>=2&&!blade&&!bag.Contains(Saw)&&Source(Saw)!=null&&Needles==1;
            var next=Next(direction);
            var reverse=Next(-direction);
            if(!control&&next!=null&&reverse!=null&&s.N>1&&bag.Contains("indicator remote")&&Threat(next)>=Threat(reverse)+4){
                Use("indicator remote");direction=-direction;
                return Finish("改变出手顺序，避开"+next.Name+"的高风险反击");
            }
            if(control&&(!saveSaw||bag.Contains(ctrl)||s.hp<=2&&s.players.Count>0)){
                var blocked=rivals.Where(x=>!x.blocked&&!(multi&&sure&&x==target&&enemy<=2&&sawReady)).OrderByDescending(x=>Threat(x)+(x==next?4:0)).FirstOrDefault();
                if(blocked!=null){
                    Use(ctrl,Source(ctrl)!=null&&(!bag.Contains(ctrl)||Needles>1),multi?"控"+blocked.Name:"");
                    blocked.blocked=true;skip=s.duel;
                }
            }
            danger=MainThreat();
            sawThreat=danger!=null&&danger.Has(Saw);
            // Deny a lethal double hit before spending the last syringe on healing.
            if(!skip&&!blade&&s.hp==2&&enemy>1&&s.N>1&&sawThreat&&p[0]>=.5&&Source(Saw)!=null&&
               (danger.Has(Glass)||danger.Has(Inv)||danger.Has(Cuff)||danger.Has(Jam)))Use(Saw,true);
            if(needHeal&&Have(Smoke)&&(!saveSaw||bag.Contains(Smoke)||s.hp==1))
                Use(Smoke,Source(Smoke)!=null&&!saveSaw);
            if(!skip&&s.N==2&&!blade&&sure&&s.l-(s.flip?0:1)==1&&Have(Beer)&&(s.hp==1||s.hp==2&&sawThreat)){
                Use(Beer);return Finish("先退弹，避免把最后一发实弹留给对方");
            }
            if(!skip&&s.N>1&&!s.cut&&Have(Med)&&!saveSaw&&!blade&&
               (s.hp>=2&&s.cap-s.hp>=2||s.hp==2&&s.cap>=3&&sawThreat&&enemy>2||
                s.hp==1&&s.cap>1&&enemy>(Have(Saw)||blade?2:1)&&danger!=null&&Threat(danger)>=6)){
                Use(Med);return Finish("过期药可能扣 1 血，冒险应对反击");
            }
            if(unknown&&!blade&&Have(Glass)){Use(Glass);return Finish("先验弹，保留已取得的行动权");}
            if(!blade&&enemy>1&&Source(Saw)!=null&&(sure||p[0]>=.5||!Have(Beer)))Use(Saw,true);
            if(!skip&&Source(Smoke)!=null&&s.N>1&&!s.cut&&(s.hp<s.cap||enemy<s.cap||sure||Needles>1||Threat(Source(Smoke))<=3))
                Use(Smoke,true);
            if(unknown&&!skip&&p[1]<=.5&&Have(Beer)&&!blade&&(!s.duel||s.players.Count==0||!bag.Contains(Beer)||s.u>0)){
                Use(Beer);return Finish("退弹后再算，暂不交出回合");
            }
            if(sure&&!blade&&enemy>1&&Have(Saw))Use(Saw);
        }
        if(safe)return Finish("确定空弹，保留行动权","打自己");
        if(sure)return Finish(s.locked&&!blade&&enemy>1?"已拿枪，不能再用手锯":blade?"实弹可造成双倍伤害":"已确认实弹",aim);
        bool self=false;
        if(s.duel&&s.players.Count==1&&s.u==0&&s.N<=10&&!blade){
            var available=s.locked?new List<string>():new List<string>(bag);
            if(!skip){available.RemoveAll(i=>i==Cuff||i==Jam);}
            var d=new Duel(s,target,available,skip);
            double best=Math.Max(d.shoot,d.risk);
            if(!s.locked&&d.med>Math.Max(best,d.beer)+.055){Use(Med);return Finish("高风险保命，服药失败会失去 1 血");}
            if(!s.locked&&d.beer>best-.004&&bag.Contains(Beer)){Use(Beer);return Finish("考虑对方反击后，先退弹再判断");}
            self=p[1]<.5&&s.hp>1&&d.risk>d.shoot+.025;
        }
        if(!s.locked&&!blade&&!self&&enemy>1&&Have(Saw)&&p[0]>=.5)Use(Saw);
        string msg=(steps.Any(x=>x.Contains("逆转器"))?"反转后命中 ":"预计命中 ")+Round.Range(p[0],p[1]);
        if(self)msg="争取保留回合，自伤风险 "+Round.P(p[0]);
        else if(!s.duel)msg+=" · 干扰仅跳过一人";
        else if(skip)msg+=" · 已限制对方";
        else if(s.hp==1)msg+=" · 自伤可能出局";
        return Finish(msg,self?"打自己":aim);
    }
}