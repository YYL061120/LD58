using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>The cubicle: computer, phone book (desk phone) and address book (car keys).</summary>
    public class DeskView : MonoBehaviour
    {
        Hotspot computer, phone, keys;
        TextMeshProUGUI stickyText;
        RectTransform sticky, stickyPivot;
        GameUIRoot ui;

        public void Build(GameUIRoot root, GameFlow flow)
        {
            ui = root;
            var a = ui.art;
            UIKit.FullImg(transform, "Desk", a.desk, Color.white);
            // each hover sprite redraws its object a little brighter; it springs up around the object's middle
            // (drawings: monitor 319..1116 x 220..833, phone 0..374 x 765..1067, keys 1152..1260 x 360..518)
            computer = Spot("Computer", 325, 225, 785, 600, a.deskComputerHover, 717, 526, 1.035f, flow.OpenComputer, "Computer: messages and debtor files");
            phone = Spot("Phone", 0, 770, 373, 300, a.deskPhoneHover, 187, 916, 1.06f, flow.OpenPhoneBook, "Phone: call a debtor");
            keys = Spot("Keys", 1135, 345, 140, 190, a.deskKeysHover, 1204, 366, 1.08f, flow.OpenAddressBook, "Car keys: address book and home visits");
            keys.popSwing = 10f;                  // they hang from a hook: swing when the pointer arrives
            BuildSticky();
            computer.followers = new Transform[] { stickyPivot };
            BuildEgg(flow);
            if (MoneyManager.I) MoneyManager.I.OnMoneyChanged += RefreshSticky;
            if (CaseManager.I) CaseManager.I.OnCasesChanged += RefreshSticky;
            Loc.Changed += RefreshSticky;
            RefreshSticky();
        }

        void OnDestroy()
        {
            if (MoneyManager.I) MoneyManager.I.OnMoneyChanged -= RefreshSticky;
            if (CaseManager.I) CaseManager.I.OnCasesChanged -= RefreshSticky;
            Loc.Changed -= RefreshSticky;
        }

        /// <summary>A sticky note on the monitor with the week's target, so the goal is always in sight.</summary>
        void BuildSticky()
        {
            var s = GameArt.UI("sticky");
            // laid exactly over the blank note drawn on the monitor (914..1088 x 239..404 in the desk art), so there is only one
            // it grows with the monitor when the computer is hovered, so it sits in a rect pivoted on the monitor's middle
            stickyPivot = UIKit.Pivot(transform, "StickyPivot", 717, 526);
            var img = UIKit.Img(stickyPivot, "Sticky", s, 896, 226, 210, 194, s ? Color.white : new Color(0.98f, 0.92f, 0.35f), raycast: true);
            sticky = img.rectTransform;
            stickyText = UIKit.Text(img.transform, "Text", "", 12, 18, 176, 150, 28, UIKit.Ink, TextAlignmentOptions.Center);
            stickyText.lineSpacing = -4;
            img.transform.localEulerAngles = new Vector3(0, 0, 3);
            var sp = img.gameObject.AddComponent<Springy>();
            sp.hover = 1.06f; sp.tilt = true;
            Juice.Center(sticky);
        }

        void RefreshSticky()
        {
            var m = MoneyManager.I;
            if (!m || !stickyText) return;
            int left = Mathf.Max(0, m.Target - m.totalCollected);
            stickyText.text = left > 0
                ? $"<size=22>{Loc.T("THIS WEEK")}</size>\n{MoneyManager.Usd(m.Target)}\n<size=22><color=#b02020>{Loc.F("{0} to go", MoneyManager.Usd(left))}</color></size>"
                : $"<size=22>{Loc.T("THIS WEEK")}</size>\n<color=#2a7a3a>{Loc.T("DONE!")}</color>\n<size=22>{MoneyManager.Usd(m.totalCollected)}</size>";
            if (isActiveAndEnabled) Juice.Punch(sticky, 0.08f, 0.3f);
        }

        Hotspot Spot(string name, float x, float y, float w, float h, Sprite art, float cx, float cy, float scale, Action click, string hint)
        {
            var hs = UIKit.PopHotspot(transform, name, x, y, w, h, art, cx, cy, click, scale);
            var bar = UIKit.Img(hs.hover.transform, "HintBar", null, 370, 1010, 700, 52, new Color(0, 0, 0, 0.7f));
            UIKit.Text(bar.transform, "Hint", hint, 0, 0, 700, 52, 34, Color.white, TextAlignmentOptions.Center);
            return hs;
        }

        /// <summary>
        /// The little face in the monitor's taskbar (640..667 x 693..716 in the desk art). Rest the pointer on it for
        /// two seconds and it wakes up; click it then for a game of snake. Until it wakes, a click opens the computer.
        /// </summary>
        void BuildEgg(GameFlow flow)
        {
            // a child of the computer hotspot, so moving onto it does not count as leaving the computer
            var spot = UIKit.Img(computer.transform, "Egg", null, 640 - 8 - 325, 693 - 8 - 225, 44, 40, new Color(0, 0, 0, 0), raycast: true);
            var face = UIKit.Img(spot.transform, "Face", GameArt.UI("egg_face"), 2, 3, 40, 35, Color.white);
            Juice.Center(face.rectTransform);
            var tip = UIKit.Img(spot.transform, "Tip", null, -78, -64, 200, 50, new Color(0.05f, 0.05f, 0.08f, 0.92f));
            GameArt.Skin(tip, "panel_dark");
            UIKit.Text(tip.transform, "Text", "play?", 0, 0, 200, 50, 30, UIKit.Gold, TextAlignmentOptions.Center);
            Juice.Center(tip.rectTransform);
            face.gameObject.SetActive(false);
            tip.gameObject.SetActive(false);
            var egg = spot.gameObject.AddComponent<EggSpot>();
            egg.host = computer;
            egg.face = face;
            egg.tip = tip.rectTransform;
            egg.tipHome = tip.rectTransform.anchoredPosition;
            egg.ui = ui;
            egg.canUse = () => !flow.DevBusy && computer.interactable;
            egg.onOpen = () => SnakeGame.Show(ui);
        }

        public void SetInteractable(bool on) => computer.interactable = phone.interactable = keys.interactable = on;
    }

    /// <summary>The taskbar face on the desk monitor: wakes after a two-second hover, then opens the snake game.</summary>
    public class EggSpot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Hotspot host;
        public Image face;
        public RectTransform tip;
        public Vector2 tipHome;
        public GameUIRoot ui;
        public Func<bool> canUse;
        public Action onOpen;
        float since = -1;
        bool armed;

        void OnEnable() => Sleep();
        void OnDisable() => Sleep();

        public void OnPointerEnter(PointerEventData e) => since = Time.unscaledTime;

        public void OnPointerExit(PointerEventData e)
        {
            since = -1;
            Sleep();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (armed && e.button == PointerEventData.InputButton.Left)
            {
                ui.Sfx("select", 0.8f);
                Juice.Punch(face.transform, 0.3f, 0.3f);
                Sleep();
                since = -1;
                onOpen?.Invoke();
                return;
            }
            host.OnPointerClick(e);               // not awake yet: it is just part of the screen
        }

        void Update()
        {
            if (since < 0 || (canUse != null && !canUse())) return;
            float held = Time.unscaledTime - since;
            if (!armed)
            {
                // the last second before it wakes: a faint tremble, so a curious player keeps the pointer there
                if (held > 1f)
                {
                    face.gameObject.SetActive(true);
                    face.color = new Color(1, 1, 1, Mathf.Clamp01((held - 1f) * 2f));
                    float k = held - 1f;
                    face.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(Time.unscaledTime * 40f) * 4f * k);
                }
                if (held >= 2f) Wake();
                return;
            }
            // awake: bobs and wiggles like an app icon begging to be opened
            float t = Time.unscaledTime;
            face.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 9f) * 8f);
            tip.anchoredPosition = tipHome + new Vector2(0, Mathf.Round(Mathf.Abs(Mathf.Sin(t * 4f)) * 6f));
        }

        void Wake()
        {
            armed = true;
            face.gameObject.SetActive(true);
            face.color = Color.white;
            face.transform.localScale = Vector3.one * 0.6f;
            Juice.Scale(face.transform, 1.9f, 0.6f, Ease.OutElastic);
            tip.gameObject.SetActive(true);
            Juice.PopIn(tip, 0.5f, 0.3f);
            ui.Sfx("pop", 0.9f);
            ui.Sfx("unlock", 0.5f);
        }

        void Sleep()
        {
            armed = false;
            if (face) { Juice.Kill(face.transform); face.transform.localScale = Vector3.one; face.transform.localEulerAngles = Vector3.zero; face.gameObject.SetActive(false); }
            if (tip) tip.gameObject.SetActive(false);
        }
    }
}
