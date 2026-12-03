using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace DebtJam.UI
{
    public class TitleView : MonoBehaviour
    {
        Action onStart;
        bool started;

        public void Build(GameUIRoot ui)
        {
            var a = ui.art;
            UIKit.FullImg(transform, "Bg", a.titleBg, a.titleBg ? Color.white : new Color(0.1f, 0.1f, 0.14f));
            if (a.titleLogo) UIKit.FullImg(transform, "Logo", a.titleLogo, Color.white);
            else UIKit.Text(transform, "Logo", "DEBTLINE", 0, 200, GameUIRoot.W, 200, 140, Color.white, TextAlignmentOptions.Center);

            if (a.titleButton) UIKit.FullImg(transform, "Button", a.titleButton, Color.white);
            var hover = UIKit.FullImg(transform, "ButtonHover", a.titleButton, a.titleButton ? new Color(1f, 0.95f, 0.6f, 0.55f) : new Color(1, 1, 1, 0.1f));
            if (!a.titleButton) UIKit.Text(transform, "Start", "START", 285, 588, 855, 186, 90, Color.white, TextAlignmentOptions.Center);
            UIKit.Hotspot(transform, "Hot_Start", 285, 588, 855, 186, hover.gameObject, () =>
            {
                if (started) return;
                started = true;
                onStart?.Invoke();
            });
            UIKit.Text(transform, "Credit", "Ludum Dare 58 - remake build", 0, 1030, GameUIRoot.W - 24, 40, 24, new Color(1, 1, 1, 0.6f), TextAlignmentOptions.MidlineRight);
        }

        public void Show(Action start)
        {
            onStart = start;
            started = false;
            gameObject.SetActive(true);
        }
    }
}
