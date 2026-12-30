using System;
using UnityEngine;
using UnityEngine.UI;

namespace CuteDefense.Chapter1
{
    public sealed partial class ChapterSelectMenu
    {
        // Portrait keys refer to offline captures of the same models used on the boards.
        sealed class GuideEntry
        {
            public readonly string name,art,tag,where,body,tip;
            public GuideEntry(string n,string a,string t,string w,string b,string h)
            {name=n;art=a;tag=t;where=w;body=b;tip=h;}
        }
        static readonly GuideEntry[] Friends={
            new("鳄鱼","middle","水 · 单体","森林水庭","水弹会追上锁定的目标，命中时让它短暂停步。","让队伍拐进鳄鱼面前的弯道，多争取一次射击。"),
            new("章鱼","octopus","水 · 范围","森林水庭","它瞄准的是一块路面。水弹爆开后，同一落点还会再炸一次。","等怪物挤成一团，再把它们引向章鱼。"),
            new("双企鹅","penguins","冰 · 光束","森林水庭","两只企鹅隔路相望。敌人穿过它们之间的连线，就会被光束击中。","沿着光束走，比横穿一下更容易连续受击。"),
            new("小鸡","chicken","火 · 穿透","森林水庭","鸡蛋沿直路滚动，穿过前排后还能打到后面的敌人。","把一长串敌人引上小鸡正对的直道。"),
            new("电耳兔","exit","电 · 收尾","森林水庭","它优先追击半血以下的敌人，对这些目标打得更疼。","先让前排伙伴削血，再让兔子守住出口。")
        };
        static readonly GuideEntry[] Foes={
            new("普通兵","EnemyMinion","先头部队","1-1 至 1-4","它常成队出现。单只压力小，密集通过时却能迅速消耗基地生命。","先观察第一只怎么走，再决定要不要给后队改道。"),
            new("厚血兵","EnemyGI","慢速 · 耐久","1-1 至 1-4","步子慢，基础生命是普通兵的六倍。它可能在后队赶上时还没被击倒。","利用慢速，把它留在多座塔都能打到的路段。"),
            new("装甲兵","EnemyArmor","护甲 · 前锋","1-2 至 1-4","护甲能抵掉一部分伤害。它往往在前面挨打，让后队一起通过。","让装甲兵走长路，别让后队跟着它一起抄近路。"),
            new("首领","EnemyBoss","首领 · 压轴","1-4 最后一波","它夹在装甲前锋和后续队伍之间。若突破终点，一次就会扣掉 5 点生命。","开波前升级长路旁的萌萌，同时给后队留一道防线。"),
            new("火星小怪","ch1_1","火 · 集群","2-1 / 2-3","单只生命不高，但常常一只紧跟一只。","把整队引进章鱼的爆炸范围。"),
            new("焰脊兵","ch1_0","火 · 步兵","2-1 / 2-4","比火星小怪更耐打，稀疏的队形不容易被一次爆炸清掉。","用水属性攻击克制它，给鳄鱼留够射击时间。"),
            new("风鳍小怪","ch1_2","风 · 轻兵","2-3 / 2-4","个头小、脚步快，湿润也不会让它减速。","提前对准冰系火力，别等它到了出口才转桥。"),
            new("风梭","ch1_3","风 · 突进","2-3","它比风鳍小怪更快，也更耐打，能迅速穿过短路段。","开波前选好长路线，让它穿过企鹅的光束。"),
            new("水纹兵","ch1_4","水 · 步兵","2-4","受伤降至半血时会加快脚步，最后一段尤其容易漏怪。","让后段电系火力接手已经受伤的目标。"),
            new("风·快兵","WindRunner","风 · 快速","2-2 森林水庭","跑得快，湿润无法拖慢它。它的弱点是冰属性攻击。","先调桥，再开波；把快兵送到企鹅线上。"),
            new("厚血风·快兵","WindRunner","风 · 强化","2-2 森林水庭","和普通风兵跑得一样快，生命从 396 提高到 456。","一次横穿可能不够，优先延长它在射界里的路程。"),
            new("冰壳兵","IceShell","冰 · 减伤","2-2 森林水庭","冰壳能减少受到的伤害，同时附着火与冰时，冰壳的减伤会失效。","让企鹅和小鸡先后打中同一个目标。"),
            new("厚血冰壳兵","IceShell","冰 · 强化","2-2 森林水庭","生命从 468 提高到 540，仍有冰壳减伤。","先让火与冰重叠，再把它引入下一段火力。"),
            new("水·群兵","WaterPack","水 · 集群","2-2 森林水庭","常以队伍出现，半血后会提速。落单的残血兵也可能冲到终点。","让电耳兔守后段，追击先冲出来的那一只。"),
            new("厚血水·群兵","WaterPack","水 · 强化","2-2 森林水庭","生命从 396 提高到 456，仍会在半血后加速。","先打整队，再留一段电系射界收尾。")
        };

        void GuideButton(Transform parent,string id,string text,int x,int y,int w,int h,Action action,bool gold=false)
        {
            var b=MakeButton(parent,id,x,y,w,h,gold?Gold:Card,action);
            Label(b.transform,text,0,0,w,h,22,action==null?Muted:gold?Ink:Paper,TextAnchor.MiddleCenter,true);
        }
        void GuideIntro()
        {
            StartPage("Field guide","萌萌防线   /   守庭手册","萌萌图鉴");
            GuideButton(page,"Close guide","返回主页",748,63,168,50,ShowChapters);
            var spread=Block(page,"Intro spread",44,161,872,295,Card,true).transform;
            foreach (var chapter in chapters ?? Array.Empty<Chapter>())
            {
                if (chapter?.stages == null) continue;
                var forest = Array.Find(chapter.stages, stage => stage?.scene == "Level_4");
                if (forest == null) continue;
                Picture(spread,forest.preview,12,12,375,271);
                break;
            }
            Label(spread,"玩法介绍",414,19,420,32,20,Gold);
            Label(spread,"守住这座水庭",414,52,430,62,38,Paper,bold:true);
            Label(spread,"萌萌们守在固定塔位，会自动攻击。你来转桥、移梯，让怪物在它们的射程里多走一段路。",414,124,421,126,25,Pale,TextAnchor.UpperLeft);
            Label(page,"先看来敌，再手动开波。清场后，可花金币升级萌萌。",48,473,858,44,24,Paper);
            GuideButton(page,"Guide friends","守庭萌萌  /  5 位",44,544,420,62,()=>GuideIndex(false,0));
            GuideButton(page,"Guide enemies","来敌档案  /  15 张",484,544,432,62,()=>GuideIndex(true,0),true);
        }
        void GuideIndex(bool foe,int p)
        {
            var entries=foe?Foes:Friends;int pages=(entries.Length+5)/6;
            StartPage("Guide index","萌萌图鉴   /   卡片目录",foe?"来敌档案":"守庭萌萌");
            GuideButton(page,"Guide contents","图鉴首页",748,63,168,50,GuideIntro);
            for(int j=0;j<6&&p*6+j<entries.Length;j++){
                int index=p*6+j;var e=entries[index];
                var b=MakeButton(page,"Entry "+index,44+(j%2)*446,161+(j/2)*118,426,104,Card,()=>GuideDetail(foe,index));
                Portrait(b.transform,e,8,8,88);
                Label(b.transform,e.name,116,11,300,46,29,Paper,bold:true);
                Label(b.transform,e.tag,118,60,245,30,20,Gold);
                Label(b.transform,">",373,59,32,32,24,Pale,TextAnchor.MiddleCenter);
            }
            Label(page,foe?"选择卡片，查看怪物与应对方法":"选择卡片，查看攻击与搭配技巧",46,553,476,46,22,Muted);
            Pager(p,pages,575,552,341,delta=>GuideIndex(foe,p+delta));
        }
        void Portrait(Transform parent,GuideEntry e,int x,int y,int size)
        {
            Picture(parent,Resources.Load<Texture2D>("GuidePortraits/"+e.art),x,y,size,size);
        }
        void GuideDetail(bool foe,int index)
        {
            var es=foe?Foes:Friends;var e=es[index];
            StartPage("Guide detail","萌萌图鉴   /   "+(foe?"来敌档案":"守庭萌萌"),e.name);
            GuideButton(page,"Back to index","返回目录",748,63,168,50,()=>GuideIndex(foe,index/6));
            var body=Block(page,"Specimen card",44,163,872,359,Card,true).transform;
            Portrait(body,e,14,14,302);
            Label(body,$"档案   {index+1:00} / {es.Length:00}",21,315,290,36,19,Gold,TextAnchor.MiddleCenter);
            Label(body,e.tag,344,15,485,42,29,Paper,bold:true);
            Label(body,(foe?"出没  /  ":"技能参照  /  ")+e.where,346,62,498,37,21,Gold);
            Block(body,"Ink rule",346,108,492,2,Edge);
            Label(body,e.body,346,124,490,104,25,Paper,TextAnchor.UpperLeft);
            Label(body,foe?"应对方法":"搭配技巧",346,229,480,34,20,Gold,bold:true);
            Label(body,e.tip,346,271,490,82,24,Pale,TextAnchor.UpperLeft);
            GuideButton(page,"Previous entry","上一张",44,552,164,54,index>0?()=>GuideDetail(foe,index-1):null);
            Label(page,$"{index+1:00}   /   {es.Length:00}",330,552,300,54,24,Muted,TextAnchor.MiddleCenter);
            GuideButton(page,"Next entry","下一张",752,552,164,54,index+1<es.Length?()=>GuideDetail(foe,index+1):null);
        }
    }
}
