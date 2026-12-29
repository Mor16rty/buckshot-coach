using System;
using System.Linq;
using System.Collections.Generic;

// Inputs are public seat snapshots and locally observed evidence only.
class Rival {
    public int seat, hp;
    public bool blocked;
    public List<string> bag=new List<string>();
    public string Name { get {return seat<0?"庄家":(seat+1)+"号";} }
    public bool Has(string id){return bag.Contains(id);}
    public Rival Clone(){var r=(Rival)MemberwiseClone();r.bag=new List<string>(bag);return r;}
    public static Rival Parse(string tag){
        string[] f=tag.Substring(7).Split(':');
        int id,h;
        if(f.Length!=4||!int.TryParse(f[0],out id)||!int.TryParse(f[1],out h)||id< -1||id>4||h<1||h>99)return null;
        return new Rival{seat=id,hp=h,blocked=f[2]=="1",bag=f[3].Split(';').Where(x=>x!="").Select(Strategy.Key).ToList()};
    }
}

// Look ahead through a public tray. Probabilities are conditional on observations,
// never on a sampled or queried sequence. Scores are heuristics, not win rates.
class Duel {
    const int Saw=1,Cuff=2,Glass=4,Inv=8,Beer=16,Smoke=32,Med=64,Phone=128,Needle=256,Saw2=512,Glass2=1024;
    readonly Round s;
    readonly int n;
    readonly Dictionary<long,double> cache=new Dictionary<long,double>();
    public double shoot,risk,beer=-1,med=-1;
    int heldAtAim;
    int Flags(IEnumerable<string> items){
        int v=0;
        foreach(var item in items)switch(Strategy.Key(item)){
            case "handsaw":v|=(v&Saw)>0?Saw2:Saw;break;
            case "handcuffs":case "jammer":v|=Cuff;break;
            case "magnifier":v|=(v&Glass)>0?Glass2:Glass;break;
            case "inverter":v|=Inv;break;
            case "beer":v|=Beer;break;
            case "cigarettes":v|=Smoke;break;
            case "expired medicine":v|=Med;break;
            case "burner phone":v|=Phone;break;
            case "adrenaline":v|=Needle;break;
        }
        return v;
    }
    public Duel(Round state,Rival foe,List<string> own,bool skip){
        s=state;n=s.N;
        int a=Flags(own),b=Flags(foe.bag);
        if(s.locked)heldAtAim=Flags(s.held);
        if(s.saw)a|=Saw;
        if(skip)a|=Cuff;
        Score(n,s.l,s.hp,foe.hp,a,b,true,true);
    }
    double Chance(int k,int live){
        int pos=n-k+1,t;
        if(s.hints.TryGetValue(pos,out t))return t==1?1:0;
        int free=k;
        foreach(var h in s.hints)if(h.Key>pos){free--;if(h.Value==1)live--;}
        return Math.Min(1,Math.Max(0,(double)live/Math.Max(1,free)));
    }
    static double Mix(double a,double b,double weight){return a+(b-a)*weight;}
    double Score(int k,int l,int h,int e,int a,int b,bool us,bool root=false){
        if(h<=0)return 0;
        if(e<=0)return 1;
        if(k==0||cache.Count>4500)return Math.Max(.08,Math.Min(.94,.58+.145*(h-e)+.026*((a&3)-(b&3))));
        long key=((((((long)k*16+l)*128+h)*128+e)*2048+a)*2048+b)*2+(us?1:0);
        double found;
        if(cache.TryGetValue(key,out found))return found;
        if(!us&&(b&Needle)!=0){
            foreach(int bit in new[]{Cuff,Saw,Glass,Inv,Smoke,Beer,Phone}){
                if((a&bit)==0||(b&bit)!=0||bit==Cuff&&k<2)continue;
                a&=~bit;b=(b&~Needle)|bit;break;
            }
        }
        if(us&&(a&Smoke)!=0&&h<s.cap&&!s.cut&&!root){h++;a&=~Smoke;}
        if(!us&&(b&Smoke)!=0&&e<s.cap){e++;b&=~Smoke;}
        int bits=us?a:b;
        bool flip=root&&s.flip;
        double p=Chance(k,l);if(flip)p=1-p;
        int live=l-(flip?0:1),blank=l-(flip?1:0);
        int dmg=(bits&Saw)!=0?2:1;
        bool again=(bits&Cuff)!=0;
        int spent=bits&~(Saw|Cuff|Glass|Phone);
        if((bits&Saw2)!=0)spent=(spent&~Saw2)|Saw;
        if((bits&Glass2)!=0)spent=(spent&~Glass2)|Glass;
        int aa=us?spent:a,bb=us?b:spent;
        // A locked gun prevents using inventory now. Unspent items remain
        // available for the next turn and are still exposed to theft.
        if(root&&s.locked)aa|=heldAtAim;
        double hit=0,self=0,miss=0,keep=0,discard=0;
        if(p>0){
            hit=Score(k-1,live,us?h:h-dmg,us?e-dmg:e,aa,bb,us==again);
            self=Score(k-1,live,us?h-dmg:h,us?e:e-dmg,aa,bb,us==again);
            if((bits&Beer)!=0)discard+=p*Score(k-1,live,h,e,us?a&~Beer:a,us?b:b&~Beer,us);
        }
        if(p<1){
            miss=Score(k-1,blank,h,e,aa,bb,us==again);
            keep=Score(k-1,blank,h,e,root&&s.locked?heldAtAim:a,us?b:b&~Glass,us);
            if((bits&Beer)!=0)discard+=(1-p)*Score(k-1,blank,h,e,us?a&~Beer:a,us?b:b&~Beer,us);
            if((bits&Inv)!=0&&((bits&Glass)!=0||(us?p==0:l==0))){
                double converted=Score(k-1,blank,us?h:h-dmg,us?e-dmg:e,aa&~(us?Inv:0),bb&~(us?0:Inv),us==again);
                keep=us?Math.Max(keep,converted):Math.Min(keep,converted);
            }
        }
        double fire=p*hit+(1-p)*miss,own=p*self+(1-p)*keep,v=Math.Max(fire,own);
        if(!us){
            if((bits&Glass)!=0||l==0||l==k)v=p*hit+(1-p)*keep;
            else{
                v=Mix(own,fire,l*2>=k?.72:.48);
                if((bits&Inv)!=0&&l*2<k){
                    double reverse=0;
                    if(p<1)reverse+=(1-p)*Score(k-1,blank,h-dmg,e,a,bb&~Inv,!again);
                    if(p>0)reverse+=p*Score(k-1,live,h,e,a,bb&~Inv,!again);
                    v=Mix(v,reverse,.8);
                }
                if((bits&Beer)!=0&&k>1&&l*2<=k)v=Mix(v,discard,(bits&Inv)==0?.55:.15);
                if((bits&Phone)!=0&&k>2)v=Mix(v,p*hit+(1-p)*keep,1.0/(k-1));
            }
            if((bits&Med)!=0&&s.cap-e>=2&&e>=2)
                v=Mix(v,(Score(k,l,h,e-1,a,b&~Med,false)+Score(k,l,h,e+2,a,b&~Med,false))/2,.4);
        }else{
            if((bits&Beer)!=0)v=Math.Max(v,discard);
            if(root){
                shoot=fire;risk=own;
                if((bits&Beer)!=0)beer=discard;
                if((bits&Med)!=0&&h==1&&!s.cut&&s.cap>1)med=.5*Score(k,l,Math.Min(s.cap,h+2),e,a&~Med,b,true);
            }
        }
        return cache[key]=v;
    }
}
