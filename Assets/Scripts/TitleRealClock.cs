using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace MeowKitchen
{
    [RequireComponent(typeof(Text))]
    public sealed class TitleRealClock : MonoBehaviour
    {
        Text label;
        long displayedMinute = long.MinValue;

        void OnEnable() => Refresh();
        void Update() => Refresh();

        void Refresh()
        {
            if (!label) label = GetComponent<Text>();
            var now = DateTime.Now;
            long minute = now.Ticks / TimeSpan.TicksPerMinute;
            if (displayedMinute == minute) return;
            displayedMinute = minute;
            label.text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
