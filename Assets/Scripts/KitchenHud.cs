using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        GUIStyle titleStyle, bodyStyle, smallStyle, bigStyle, keyStyle;
        readonly Color ink=new Color(.18f,.25f,.22f), muted=new Color(.42f,.46f,.4f), paper=new Color(.99f,.97f,.9f,.97f), accent=new Color(.83f,.47f,.24f), green=new Color(.31f,.49f,.38f);
        void Styles()
        {
            if(titleStyle!=null) return;
            titleStyle=new GUIStyle(GUI.skin.label){font=world.chineseFont,fontSize=24,fontStyle=FontStyle.Bold,wordWrap=true}; titleStyle.normal.textColor=ink;
            bodyStyle=new GUIStyle(titleStyle){fontSize=18,fontStyle=FontStyle.Normal};
            smallStyle=new GUIStyle(bodyStyle){fontSize=15}; smallStyle.normal.textColor=muted;
            bigStyle=new GUIStyle(titleStyle){fontSize=34};
            keyStyle=new GUIStyle(bodyStyle){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold}; keyStyle.normal.textColor=Color.white;
        }
        void Fill(Rect rect,Color color) { Color prev=GUI.color; GUI.color=color; GUI.DrawTexture(rect,Texture2D.whiteTexture); GUI.color=prev; }
        void Text(Rect rect,string value,GUIStyle style) { GUI.Label(rect,value,style); }
        void Card(Rect r) { Fill(new Rect(r.x+3,r.y+4,r.width,r.height),new Color(.12f,.19f,.15f,.13f)); Fill(r,paper); }
        bool Button(Rect rect,string value,bool primary=true)
        {
            Fill(rect,primary?green:new Color(.87f,.88f,.8f));
            Text(rect,value,primary?keyStyle:new GUIStyle(keyStyle){normal={textColor=ink}});
            return GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }
        /// <summary>M1-D2a：订单卡上那句「N 份饼 / 料 ×N」直接由 OrderDef 给，别再写死第一单。</summary>
        string OrderRequest(OrderDef order) { return order == null ? "没有待做的饼" : order.RequestLine(); }
        void OnGUI()
        {
            if(model==null || world==null) return;
            Styles();
            float scale=Mathf.Min(Screen.width/1440f,Screen.height/900f);
            float offsetX=(Screen.width-1440*scale)/2, offsetY=(Screen.height-900*scale)/2;
            GUI.matrix=Matrix4x4.TRS(new Vector3(offsetX,offsetY),Quaternion.identity,Vector3.one*scale);
            Card(new Rect(28,24,470,87));
            Text(new Rect(46,36,435,35),"喵不是蛋烘糕手吗！",titleStyle);
            Text(new Rect(47,75,430,25),"第 "+(model.book.index+1)+" / "+model.book.orders.Length+" 单 · 盘内加料 / " + settings.processingSeconds.ToString("0.#") + " 秒加工",smallStyle);
            Card(new Rect(1100,24,312,132));
            Text(new Rect(1120,39,270,29),model.settled?"下一位客人":"("+(model.book.Current==null?"":model.book.Current.customer)+") "+(model.served?"已收到餐":"的订单"),titleStyle);
            Text(new Rect(1120,76,270,30),OrderRequest(model.book.Current),bodyStyle);
            // M1-D2c：售价也从单子里读，别只报余额——玩家得先知道这单值几条鱼。
            string price=model.book.Current==null?"":model.served?"本单 "+model.moneyOnTable+" 条待收":"售价 "+model.book.Current.price+" 条";
            Text(new Rect(1120,113,270,24),"金色小鱼干  "+model.balance+(price==""?"":"　·　"+price),smallStyle);
            Card(new Rect(28,126,470,102));
            Text(new Rect(46,137,430,24),"现在可以做什么",smallStyle);
            Text(new Rect(46,165,430,57),model.NextStep(),bodyStyle);
            if(model.pan!=null) {
                Card(new Rect(1100,172,312,102));
                GUIStyle panText=new GUIStyle(bodyStyle); panText.normal.textColor=model.IsFire || model.pan.burnt ? accent:green;
                Text(new Rect(1120,185,272,30),"饼锅 · "+model.PanStage,panText);
                Fill(new Rect(1120,231,270,8),new Color(.82f,.83f,.76f));
                Fill(new Rect(1120,231,270*Mathf.Clamp01(model.bakeTime/(settings.bakingStageSeconds*4)),8),model.IsFire?accent:green);
                Text(new Rect(1120,247,270,24),"留意颜色和提示音，熟了及时取出",smallStyle);
            }
            // M1-D2c：红点跟着「有没有一条没看过的评价」，而不是跟着 served（收钱后 served 会复位）。
            if(model.rated!=null && model.HasUnreadReviews) {
                Fill(new Rect(1223,292,12,12),accent);
                Text(new Rect(1242,284,170,30),"Tab · 新评价",bodyStyle);
            }
            if(started && !Paused) {
                Fill(new Rect(716,446,8,8),new Color(1,1,1,.9f));
                Card(new Rect(370,716,700,115));
                string target=focus?focus.title:floorFocus?floorFocus.item.Name:"对准台面或物件";
                // M1-D1c：两饼同盘时明示手里的料会落到第几份，免得玩家猜。
                if(floorFocus && floorFocus.item.kind==Kind.Plate && floorFocus.item.cakes.Count>1) {
                    int index=KitchenModel.TargetIndex(floorFocus.item);
                    target+="　·　"+(index>0?"目标第 "+index+" / "+floorFocus.item.cakes.Count+" 份":"两份都已对折");
                }
                string hint=focus?model.Hint(focus.spot):floorFocus?model.ItemHint(floorFocus.item):model.held!=null?"F · 放到脚前空地（也可以放到空台面）":"靠近物件，把画面中央的小点对准它";
                Text(new Rect(392,728,656,30),target,titleStyle);
                Text(new Rect(392,768,656,30),hint,bodyStyle);
                if(focus && model.CanHold(focus.spot)) {
                    Fill(new Rect(392,813,656,6),new Color(.81f,.83f,.76f));
                    Fill(new Rect(392,813,656*model.Progress(focus.spot),6),green);
                }
                else if(floorFocus && model.CanWorkPlate(floorFocus.item)) {
                    Fill(new Rect(392,813,656,6),new Color(.81f,.83f,.76f));
                    Fill(new Rect(392,813,656*model.held.progress/settings.processingSeconds,6),green);
                }
                Card(new Rect(28,728,316,103));
                Text(new Rect(46,741,280,23),"手里拿着",smallStyle);
                Text(new Rect(46,772,280,49),model.held==null?"空手":model.held.Name,bodyStyle);
                Text(new Rect(30,844,1380,30),"WASD 移动   鼠标转视角   F 拿放 / 按住加工   E 对折   Tab 平板（设置 / 评价 / 上新 / 订货 / 排行）   Esc 暂停   按住右键显示指针",smallStyle);
                Text(new Rect(390,665,690,45),model.message,smallStyle);
            }
            if(!started) Intro();
            else if(menuOpen) Menu();
            else if(tablet.IsOpen) Tablet();
            else if(!Application.isFocused && !automated) {
                Fill(new Rect(0,0,1440,900),new Color(.1f,.16f,.13f,.55f));
                Card(new Rect(440,330,560,170)); Text(new Rect(480,360,480,44),"已暂停 · 点击游戏窗口继续",titleStyle);
                Text(new Rect(480,419,480,40),"切到其他窗口时，锅和加工计时都会停下。",bodyStyle);
            }
        }
        void Intro()
        {
            Fill(new Rect(0,0,1440,900),new Color(.1f,.16f,.13f,.52f)); Card(new Rect(390,236,660,456));
            Text(new Rect(430,268,580,28),"今天一共 "+model.book.orders.Length+" 位客人",smallStyle);
            Text(new Rect(430,307,580,55),"老板，开门啦！",bigStyle);
            Text(new Rect(430,378,580,86),(model.book.Current==null?"今天的客人都走了。":model.book.Current.customer+"想要"+OrderRequest(model.book.Current)+"。")+"\n先熟悉厨房，照着左上角提示慢慢做。",bodyStyle);
            Text(new Rect(430,478,580,70),"WASD 走动，鼠标看四周。\n对准物件按 F 拿放；加工要按住 F，松开可以接着做。",bodyStyle);
            Text(new Rect(430,552,580,48),"出锅先拿在手上，装进方盘后才能加料、对折。\n锅外加工 " + settings.processingSeconds.ToString("0.#") + " 秒；烘饼计时保持原样。",smallStyle);
            if(Button(new Rect(430,615,350,47),"开始营业")) { started=true; SetCursor(true); }
            if(Button(new Rect(800,615,210,47),"退出",false)) Quit();
        }
        void Menu()
        {
            Fill(new Rect(0,0,1440,900),new Color(.1f,.16f,.13f,.6f)); Card(new Rect(480,244,480,407));
            if(confirmRestart) {
                Text(new Rect(520,280,400,45),"重新开始今天的营业？",titleStyle);
                Text(new Rect(520,350,400,85),"这次的材料、钱和评价会重置。\n厨房会恢复到开始营业时。",bodyStyle);
                if(Button(new Rect(520,457,400,47),"确认清空并重开")) Restart();
                if(Button(new Rect(520,527,400,47),"返回，继续这次营业",false)) confirmRestart=false;
                return;
            }
            Text(new Rect(520,280,400,45),"先歇一会儿",bigStyle);
            Text(new Rect(520,342,400,54),"营业和烘饼已暂停。\n重新体验会清空这次的制作进度。",bodyStyle);
            if(Button(new Rect(520,421,400,47),"继续营业")) { menuOpen=false; SetCursor(true); }
            if(Button(new Rect(520,485,400,47),"清空本轮，重新体验",false)) confirmRestart=true;
            if(Button(new Rect(520,549,400,47),"退出试玩",false)) Quit();
        }
        /// <summary>
        /// U1：平板（冻结点③）。桌面 + 五个软件；桌面不是软件，只有 Esc / Tab 才关平板。
        /// 本任务只做导航、暂停与设置联动；评价的「逐条显示才清未读」归 U2，这里不写任何已读。
        /// </summary>
        void Tablet()
        {
            Fill(new Rect(0,0,1440,900),new Color(.1f,.16f,.13f,.72f));
            Card(new Rect(150,96,1140,708));
            Text(new Rect(186,118,600,40),"平板",bigStyle);
            Text(new Rect(186,162,900,26),"Tab 关平板　·　Esc 返回桌面",smallStyle);
            if(tablet.Current==TabletApp.Desktop) TabletDesktop();
            else TabletAppView();
        }
        void TabletDesktop()
        {
            Text(new Rect(186,208,900,28),"选一个软件",smallStyle);
            float x=186, y=252;
            for(int i=0;i<TabletState.Apps.Length;i++) {
                TabletApp app=TabletState.Apps[i];
                Rect r=new Rect(x+(i%5)*216,y,196,148);
                Fill(r,new Color(.9f,.88f,.79f));
                Text(new Rect(r.x+16,r.y+18,164,36),TabletState.Label(app),titleStyle);
                Text(new Rect(r.x+16,r.y+64,164,66),TabletBadge(app),smallStyle);
                if(GUI.Button(r,GUIContent.none,GUIStyle.none)) tablet.OpenApp(app);
            }
        }
        string TabletBadge(TabletApp app)
        {
            switch(app) {
                case TabletApp.Settings: return (pref.lightsOn?"灯 开":"灯 关")+"\n音量 "+pref.musicVolume+"%";
                case TabletApp.Reviews: return "共 "+model.reviews.Count+" 条\n均分 "+model.reviews.AverageStarsText;
                case TabletApp.Unlocks: return "五项配方\n教学后开放";
                case TabletApp.Supply: return "原料补货\n下单即到箱";
                case TabletApp.Ranking: return "本地排行\n第三单固定 999";
                default: return "";
            }
        }
        void TabletAppView()
        {
            Text(new Rect(186,208,900,34),TabletState.Label(tablet.Current),bigStyle);
            if(Button(new Rect(1044,206,232,44),"返回桌面  /  Esc",false)) tablet.Back();
            switch(tablet.Current) {
                case TabletApp.Settings: TabletSettings(); break;
                case TabletApp.Reviews: TabletReviews(); break;
                case TabletApp.Unlocks: TabletInfo("上新与配方",UnlockLines()); break;
                case TabletApp.Supply: TabletInfo("订货与送货",SupplyLines()); break;
                case TabletApp.Ranking: TabletInfo("本地排行",RankingLines()); break;
            }
        }
        void TabletInfo(string title,string body)
        {
            Card(new Rect(186,262,1090,470));
            Text(new Rect(214,286,1034,34),title,titleStyle);
            Text(new Rect(214,330,1034,382),body,bodyStyle);
        }
        void TabletSettings()
        {
            Card(new Rect(186,262,1090,470));
            Text(new Rect(214,286,1034,34),"店灯 / 环境音乐",titleStyle);
            if(Button(new Rect(214,342,320,52),pref.lightsOn?"店灯：开（点此关灯）":"店灯：关（点此开灯）")) SetLights(!pref.lightsOn);
            if(Button(new Rect(554,342,320,52),pref.bgmOn?"环境音乐：开（点此关）":"环境音乐：关（点此开）")) SetBgm(!pref.bgmOn);
            Text(new Rect(214,414,1034,28),"音量（只影响环境音乐，不影响点击 / 完成 / 火情提示音）",smallStyle);
            Fill(new Rect(214,452,760,26),new Color(.86f,.87f,.8f));
            Fill(new Rect(214,452,760*Mathf.Clamp01(pref.musicVolume/100f),26),green);
            Text(new Rect(990,448,230,32),pref.musicVolume+" %",titleStyle);
            if(Button(new Rect(214,494,110,44),"0",false)) SetMusicVolume(0);
            if(Button(new Rect(336,494,110,44),"-10",false)) SetMusicVolume(Mathf.Max(0,pref.musicVolume-10));
            if(Button(new Rect(458,494,110,44),"+10",false)) SetMusicVolume(Mathf.Min(100,pref.musicVolume+10));
            if(Button(new Rect(580,494,110,44),"100",false)) SetMusicVolume(100);
            Text(new Rect(214,560,1034,150),"这些值存在本机：重开本轮不会恢复默认，退出游戏再进来也还在。\n关灯只是把店里调暗，饼的熟 / 焦仍然靠颜色和提示音辨认。",smallStyle);
        }
        void TabletReviews()
        {
            Card(new Rect(186,262,1090,470));
            Text(new Rect(214,286,1034,34),"店铺评价",titleStyle);
            Text(new Rect(214,330,1034,28),"共 "+model.reviews.Count+" 条　·　均分 "+model.reviews.AverageStarsText+(model.reviews.HasUnread?"　·　有新评价":""),bodyStyle);
            float y=372;
            for(int i=model.reviews.Entries.Count-1;i>=0;i--) {
                ReviewEntry e=model.reviews.Entries[i];
                if(y>676) break;
                Text(new Rect(214,y,1034,26),e.customerName+"　·　"+e.stars+" / 5 星　·　"+e.CopiedCakeIngredientsText,bodyStyle);
                string line=e.comment;
                if(line.Length>58) line=line.Substring(0,58)+"…";
                Text(new Rect(214,y+28,1034,24),line,smallStyle);
                y+=58;
            }
            if(model.reviews.Count==0) Text(new Rect(214,y,1034,60),"第一天 · 暂无评价。把饼交到出餐口后，客人会留下一条评价。",bodyStyle);
        }
        string UnlockLines()
        {
            return "土豆、火腿、肉松、草莓、巧克力五种配料在王大锤那单的教学后自动学会并解锁，不额外扣钱。\n已解锁的配方会显示勾与「已解锁」，再次点也不会重复扣款。\n中盆 / 大盆等更大容量的器具属于后续版本，本期只在这里预告。";
        }
        string SupplyLines()
        {
            return "面粉一包 20 条小鱼干、可做 4 次；其余原料一包 20 条、各可做 2 次。\n下单成功后，补货箱会直接出现在补货窗边，不设配送倒计时，也没有送货的人。\n对着箱子按一次 F 就会把这一车原料补到货架和冰箱，箱子随即消失。\n一次只能挂一笔待收的箱子；箱子没收之前再下单会被拒绝。\n余额不足时下单会被明确拒绝，钱不会扣成负数。";
        }
        string RankingLines()
        {
            return "这是本机的固定展示：第三单交付的瞬间就记 999，不等末款到手，也不联网比对。\n重开本轮会清空订单、余额、解锁、评价与排行，但保留音量设置和你已经保存的照片。";
        }
        void Reviews() { TabletReviews(); }
        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
    }
}
