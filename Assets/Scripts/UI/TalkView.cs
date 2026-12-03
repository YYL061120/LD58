using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    public enum TalkMode { Call, Visit, Story }

    public class TalkSetup
    {
        public TalkMode mode;
        public Sprite background;
        public Sprite portrait;
        public string header;
    }

    /// <summary>Full-screen conversation: phone calls, home visits and the boss's scenes.</summary>
    public class TalkView : MonoBehaviour, IPointerClickHandler
    {
        const float CharsPerSecond = 55f;

        GameUIRoot ui;
        Image bg, dim, portrait, frame;
        Image headerBar, nameTag;
        TextMeshProUGUI header, nameText, body, more;
        RectTransform choices;
        readonly List<Button> choiceButtons = new();

        bool advance;
        bool skip;
        Button skipButton;
        int picked = -1;
        bool waitingChoice;

        public Action<DlgEvent> OnEvent;   // sound hooks

        public void Build(GameUIRoot root)
        {
            ui = root;
            bg = UIKit.FullImg(transform, "Background", null, Color.black, raycast: true);   // catches clicks to advance
            dim = UIKit.FullImg(transform, "Dim", null, new Color(0, 0, 0, 0));
            frame = UIKit.Img(transform, "PortraitFrame", null, 0, 0, 10, 10, new Color(0.08f, 0.08f, 0.1f, 0.95f));
            portrait = UIKit.Img(transform, "Portrait", null, 0, 0, 10, 10, Color.white);
            portrait.preserveAspect = true;

            headerBar = UIKit.Img(transform, "HeaderBar", null, 0, 0, GameUIRoot.W, 60, new Color(0.05f, 0.05f, 0.08f, 0.85f));
            header = UIKit.Text(headerBar.transform, "Header", "", 24, 0, GameUIRoot.W - 48, 60, 36, Color.white, TextAlignmentOptions.MidlineLeft);

            var box = UIKit.Img(transform, "Box", null, 60, 760, 1320, 280, UIKit.Panel);
            var o = box.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1, 1, 1, 0.35f); o.effectDistance = new Vector2(3, -3);
            body = UIKit.Text(box.transform, "Body", "", 40, 28, 1240, 224, 44, Color.white);
            body.lineSpacing = 8;
            more = UIKit.Text(box.transform, "More", "v", 1270, 228, 36, 40, 34, UIKit.Gold, TextAlignmentOptions.Center);

            nameTag = UIKit.Img(transform, "NameTag", null, 90, 712, 380, 54, new Color(0.16f, 0.14f, 0.24f, 0.98f));
            var o2 = nameTag.gameObject.AddComponent<Outline>();
            o2.effectColor = new Color(1, 1, 1, 0.35f); o2.effectDistance = new Vector2(2, -2);
            nameText = UIKit.Text(nameTag.transform, "Name", "", 18, 0, 344, 54, 38, UIKit.Gold, TextAlignmentOptions.MidlineLeft);

            choices = UIKit.Fill(transform, "Choices");
            // story scenes only: the intro and endings have no choices, so skipping can't change anything
            skipButton = UIKit.Button(transform, "Skip", "SKIP", 1250, 20, 170, 54, () => { skip = true; advance = true; }, 32);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && !waitingChoice) advance = true;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (waitingChoice)
            {
                for (int i = 0; i < choiceButtons.Count && i < 9; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Pick(i);
                return;
            }
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) advance = true;
        }

        void Layout(TalkSetup s)
        {
            bg.sprite = s.background;
            bg.color = s.background ? Color.white : new Color(0.06f, 0.06f, 0.08f);
            header.text = s.header ?? "";
            headerBar.gameObject.SetActive(!string.IsNullOrEmpty(s.header));
            skipButton.gameObject.SetActive(s.mode == TalkMode.Story);
            skip = false;

            portrait.sprite = s.portrait;
            portrait.gameObject.SetActive(s.portrait);
            frame.gameObject.SetActive(false);
            switch (s.mode)
            {
                case TalkMode.Call:
                    dim.color = new Color(0, 0, 0, 0.35f);
                    UIKit.Place(frame.rectTransform, 80, 110, 520, 400);
                    UIKit.Place(portrait.rectTransform, 100, 130, 480, 360);
                    frame.gameObject.SetActive(s.portrait);
                    break;
                case TalkMode.Visit:
                    dim.color = new Color(0, 0, 0, 0.15f);
                    UIKit.Place(portrait.rectTransform, 240, 70, 960, 720);
                    break;
                default:
                    dim.color = new Color(0, 0, 0, 0.2f);
                    UIKit.Place(portrait.rectTransform, 370, 130, 700, 525);
                    break;
            }
        }

        public IEnumerator Play(TalkSetup setup, DialogueRunner runner)
        {
            Layout(setup);
            body.text = ""; nameTag.gameObject.SetActive(false); more.enabled = false;
            ClearChoices();
            gameObject.SetActive(true);
            advance = false;
            yield return null;

            while (true)
            {
                if (skip) break;
                var ev = runner.Next();
                if (ev.kind == DlgEventKind.End) break;
                OnEvent?.Invoke(ev);

                if (ev.kind == DlgEventKind.Choices)
                {
                    yield return Choose(ev.choices);
                    runner.Choose(picked);
                    continue;
                }

                ShowSpeaker(ev);
                yield return Type(ev.text);
                if (skip) break;
                more.enabled = true;
                yield return WaitAdvance();
                more.enabled = false;
            }

            ClearChoices();
            gameObject.SetActive(false);
        }

        void ShowSpeaker(DlgEvent ev)
        {
            bool notice = ev.kind == DlgEventKind.Notice;
            bool narration = notice || ev.role == LineRole.System;
            nameTag.gameObject.SetActive(!narration);
            if (!narration)
            {
                bool me = ev.role == LineRole.Player;
                nameText.text = me ? "You" : ev.speaker;
                nameText.color = me ? new Color(0.6f, 0.8f, 1f) : UIKit.Gold;
            }
            body.color = notice ? UIKit.Gold : narration ? new Color(0.78f, 0.78f, 0.85f) : Color.white;
            body.fontStyle = narration && !notice ? FontStyles.Italic : FontStyles.Normal;
        }

        IEnumerator Type(string text)
        {
            body.text = text;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();
            int total = body.textInfo.characterCount;
            float shown = 0;
            advance = false;
            while (shown < total)
            {
                if (advance) { advance = false; break; }
                shown += CharsPerSecond * Time.unscaledDeltaTime;
                body.maxVisibleCharacters = Mathf.Min(total, (int)shown);
                yield return null;
            }
            body.maxVisibleCharacters = 99999;
        }

        IEnumerator WaitAdvance()
        {
            advance = false;
            float t = 0;
            while (!advance)
            {
                t += Time.unscaledDeltaTime;
                more.alpha = 0.5f + 0.5f * Mathf.Sin(t * 6f);
                yield return null;
            }
            advance = false;
        }

        IEnumerator Choose(List<DlgChoice> list)
        {
            ClearChoices();
            picked = -1;
            const float width = 1120, x = 160;
            float bottom = 740;
            var heights = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                float keep = body.fontSize;
                body.fontSize = 36;
                var size = body.GetPreferredValues($"{i + 1}. {list[i].label}", width - 48, 0);
                body.fontSize = keep;
                heights[i] = Mathf.Max(64, size.y + 26);
            }
            float y = bottom;
            for (int i = list.Count - 1; i >= 0; i--) y -= heights[i] + 12;
            for (int i = 0; i < list.Count; i++)
            {
                int idx = i;
                var b = UIKit.Button(choices, "Choice" + i, $"{i + 1}. {list[i].label}", x, y, width, heights[i], () => Pick(idx), 36);
                var label = b.Label();
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                UIKit.Place(label.rectTransform, 24, 0, width - 48, heights[i]);
                choiceButtons.Add(b);
                y += heights[i] + 12;
            }
            waitingChoice = true;
            while (picked < 0) yield return null;
            waitingChoice = false;
            ClearChoices();
        }

        void Pick(int i) { if (waitingChoice && picked < 0) picked = i; }

        void ClearChoices()
        {
            choiceButtons.Clear();
            UIKit.Clear(choices);
            waitingChoice = false;
        }
    }
}
