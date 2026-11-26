using System;
using System.Collections;
using System.Globalization;
using MeowKitchen;
using UnityEngine;
using UnityEngine.UI;
using NiniUI.BasicMotion;
using System.Linq;

namespace NiniUI.TabletDesktop
{
    public sealed class TabletDesktopPage : MonoBehaviour
    {
        public Text dayText, clockText, receiptsText, unreadText, inboxTipText;
        public Image incomeFill, unreadBadge;
        public Button[] actionButtons;
        [Min(1)] public long dailyIncomeTarget = 500;
        public TabletDesktopActionEvent onActionRequested = new TabletDesktopActionEvent();
        public bool Busy => Effects!=null&&Effects.Any(e=>e.Busy);
        public BasicButtonInteraction[] Effects {get;private set;}
        public float IncomeRatio { get; private set; }
        TabletDesktopSnapshot snapshot = new TabletDesktopSnapshot();
        long displayedMinute = long.MinValue;

        void Awake()
        {
            Effects=new BasicButtonInteraction[actionButtons.Length];
            for (int i = 0; i < actionButtons.Length; i++)
            {
                var action = (TabletDesktopAction)i;
                var button = actionButtons[i];
                Effects[i]=PageButtonMotion.Bind(button,()=>{if(snapshot.canInteract)KitchenAudioUi.Run(button,"tablet.desktop."+(int)action,()=>onActionRequested.Invoke(action));});
                button.onClick.AddListener(SetInteraction);
            }
            PageButtonMotion.Display((RectTransform)dayText.transform);
            PageButtonMotion.Display((RectTransform)clockText.transform);
        }

        void OnEnable() { RefreshRealClock(true); SetInteraction(); }

        void Update()
        {
            RefreshRealClock(false);
            incomeFill.fillAmount = Mathf.MoveTowards(incomeFill.fillAmount, IncomeRatio, Time.unscaledDeltaTime * 2);
        }

        public void RefreshRealClock(bool force)
        {
            var now = DateTime.Now;
            long minute = now.Ticks / TimeSpan.TicksPerMinute;
            if (!force && minute == displayedMinute) return;
            displayedMinute = minute;
            clockText.text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        public void Apply(TabletDesktopSnapshot value)
        {
            snapshot = value ?? throw new ArgumentNullException(nameof(value));
            dayText.text = "第" + DayNumber(Mathf.Max(1, value.day)) + "天 " + (value.dayStatus ?? "营业");
            receiptsText.text = value.todayReceipts.ToString(CultureInfo.InvariantCulture);
            IncomeRatio = dailyIncomeTarget > 0 ? Mathf.Clamp01((float)((double)value.todayReceipts / dailyIncomeTarget)) : 0;
            int unread = Mathf.Max(0, value.unreadReviews);
            unreadBadge.gameObject.SetActive(unread > 0);
            unreadText.text = unread > 0 ? unread.ToString(CultureInfo.InvariantCulture) : "";
            unreadBadge.rectTransform.sizeDelta = new Vector2(Mathf.Max(37, unreadText.text.Length * 12 + 13), 41);
            inboxTipText.text = unread == 0 ? "暂时没有待回复的留言，\n慢慢烙饼喵～" : "信箱里有" + unread + "条留言待回复！\n快去看看吧～";
            SetInteraction();
        }

        void SetInteraction()
        {
            for(int i=0;i<actionButtons.Length;i++)actionButtons[i].interactable=snapshot.canInteract&&(!Busy||Effects[i].Busy);
        }

        void OnDisable()
        {
            if(Effects!=null)foreach(var effect in Effects)effect.CancelPending();
        }

        public static string DayNumber(int day)
        {
            if (day <= 0) return "一";
            if (day >= 10000) return day.ToString(CultureInfo.InvariantCulture);
            const string digits = "零一二三四五六七八九";
            string[] units = { "", "十", "百", "千" };
            string result = "";
            bool zero = false;
            for (int place = 3, divisor = 1000; place >= 0; place--, divisor /= 10)
            {
                int n = day / divisor % 10;
                if (n == 0) { if (result.Length > 0) zero = true; continue; }
                if (zero) result += "零";
                zero = false;
                if (!(n == 1 && place == 1 && result.Length == 0)) result += digits[n];
                result += units[place];
            }
            return result;
        }
    }
}
