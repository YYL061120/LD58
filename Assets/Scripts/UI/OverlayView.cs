using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>Everything drawn over the game: black title cards, toasts, the confirm box and the week summary.</summary>
    public class OverlayView : MonoBehaviour
    {
        GameUIRoot ui;
        CanvasGroup cardGroup;
        TextMeshProUGUI cardTitle, cardSub, cardHint;
        bool cardClicked;

        RectTransform toastRoot;
        CanvasGroup toastGroup;
        TextMeshProUGUI toastText;
        Coroutine toastRoutine;

        GameObject confirmRoot;
        TextMeshProUGUI confirmText;
        Button confirmYes, confirmNo;
        Action onYes;

        GameObject endingRoot;
        TextMeshProUGUI endingTitle, endingBody;

        public bool Busy => cardGroup.gameObject.activeSelf || confirmRoot.activeSelf || endingRoot.activeSelf;

        public void Build(GameUIRoot root)
        {
            ui = root;

            // --- title card ---
            var card = UIKit.FullImg(transform, "Card", null, Color.black, raycast: true);
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            card.gameObject.AddComponent<ClickRelay>().onClick = () => cardClicked = true;
            cardTitle = UIKit.Text(card.transform, "Title", "", 0, 380, GameUIRoot.W, 140, 96, Color.white, TextAlignmentOptions.Center);
            cardSub = UIKit.Text(card.transform, "Sub", "", 160, 530, GameUIRoot.W - 320, 260, 46, new Color(0.8f, 0.8f, 0.85f), TextAlignmentOptions.Top);
            cardHint = UIKit.Text(card.transform, "Hint", "click to continue", 0, 960, GameUIRoot.W, 50, 32, new Color(1, 1, 1, 0.45f), TextAlignmentOptions.Center);
            card.gameObject.SetActive(false);

            // --- toast ---
            var toast = UIKit.Img(transform, "Toast", null, 270, 84, 900, 70, new Color(0.08f, 0.08f, 0.12f, 0.95f));
            toastRoot = toast.rectTransform;
            var to = toast.gameObject.AddComponent<Outline>();
            to.effectColor = new Color(1f, 0.83f, 0.35f, 0.6f); to.effectDistance = new Vector2(2, -2);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; toastGroup.interactable = false;
            toastText = UIKit.Text(toast.transform, "Text", "", 20, 0, 860, 70, 36, Color.white, TextAlignmentOptions.Center);
            toast.gameObject.SetActive(false);

            // --- confirm ---
            var shade = UIKit.FullImg(transform, "Confirm", null, new Color(0, 0, 0, 0.6f), raycast: true);
            confirmRoot = shade.gameObject;
            var box = UIKit.Img(shade.transform, "Box", null, 370, 360, 700, 330, UIKit.Panel);
            var bo = box.gameObject.AddComponent<Outline>();
            bo.effectColor = new Color(1, 1, 1, 0.35f); bo.effectDistance = new Vector2(3, -3);
            confirmText = UIKit.Text(box.transform, "Text", "", 40, 36, 620, 170, 40, Color.white, TextAlignmentOptions.Center);
            confirmYes = UIKit.Button(box.transform, "Yes", "Yes", 70, 230, 260, 64, () => { confirmRoot.SetActive(false); onYes?.Invoke(); }, 32);
            confirmNo = UIKit.Button(box.transform, "No", "No", 370, 230, 260, 64, () => confirmRoot.SetActive(false), 32);
            confirmRoot.SetActive(false);

            // --- ending summary ---
            var end = UIKit.FullImg(transform, "Ending", null, new Color(0.02f, 0.02f, 0.04f, 1f), raycast: true);
            endingRoot = end.gameObject;
            endingTitle = UIKit.Text(end.transform, "Title", "", 0, 90, GameUIRoot.W, 110, 80, Color.white, TextAlignmentOptions.Center);
            endingBody = UIKit.Text(end.transform, "Body", "", 200, 230, 1040, 640, 40, new Color(0.88f, 0.88f, 0.92f));
            endingBody.lineSpacing = 10;
            UIKit.Button(end.transform, "Replay", "Play again", 380, 900, 320, 72, () => UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex), 34);
            UIKit.Button(end.transform, "Quit", "Quit", 740, 900, 320, 72, Quit, 34);
            endingRoot.SetActive(false);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Black card with a big line and a smaller one. Fades in, waits for a click (or the time), fades out.</summary>
        public IEnumerator Card(string title, string sub, float holdSeconds = 0f, bool fadeOut = true)
        {
            var go = cardGroup.gameObject;
            go.transform.SetAsLastSibling();
            cardTitle.text = title;
            cardSub.text = sub ?? "";
            cardHint.enabled = holdSeconds <= 0f;
            if (go.activeSelf && cardGroup.alpha > 0.99f)
            {
                // already black: swap the text with a quick dip instead of fading the whole card
                cardTitle.alpha = cardSub.alpha = 0;
                for (float t0 = 0; t0 < 0.3f; t0 += Time.unscaledDeltaTime) { cardTitle.alpha = cardSub.alpha = t0 / 0.3f; yield return null; }
                cardTitle.alpha = cardSub.alpha = 1;
            }
            else
            {
                go.SetActive(true);
                cardTitle.alpha = cardSub.alpha = 1;
                yield return Fade(cardGroup, 0, 1, 0.35f);
            }
            cardClicked = false;
            float t = 0;
            while (holdSeconds > 0 ? t < holdSeconds : !cardClicked && !KeyPressed())
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (fadeOut) yield return HideCard();
        }

        public IEnumerator HideCard()
        {
            if (!cardGroup.gameObject.activeSelf) yield break;
            yield return Fade(cardGroup, 1, 0, 0.35f);
            cardGroup.gameObject.SetActive(false);
        }

        static bool KeyPressed()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
        }

        static IEnumerator Fade(CanvasGroup g, float from, float to, float time)
        {
            for (float t = 0; t < time; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / time);
                yield return null;
            }
            g.alpha = to;
        }

        public void Toast(string msg, float seconds = 2.6f)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(msg, seconds));
        }

        IEnumerator ToastRoutine(string msg, float seconds)
        {
            toastRoot.gameObject.SetActive(true);
            toastGroup.alpha = 0;
            toastText.text = msg;
            var size = toastText.GetPreferredValues(msg, 860, 0);
            toastRoot.sizeDelta = new Vector2(900, Mathf.Max(70, size.y + 28));
            toastText.rectTransform.sizeDelta = new Vector2(860, toastRoot.sizeDelta.y);
            toastRoot.SetAsLastSibling();
            yield return Fade(toastGroup, 0, 1, 0.15f);
            yield return new WaitForSecondsRealtime(seconds);
            yield return Fade(toastGroup, 1, 0, 0.4f);
            toastRoot.gameObject.SetActive(false);
            toastRoutine = null;
        }

        public void Confirm(string msg, string yes, string no, Action yesAction)
        {
            confirmText.text = msg;
            confirmYes.Label().text = yes;
            confirmNo.Label().text = no;
            onYes = yesAction;
            confirmRoot.transform.SetAsLastSibling();
            confirmRoot.SetActive(true);
        }

        public void ShowEnding(string title, string body)
        {
            endingTitle.text = title;
            endingBody.text = body;
            endingRoot.transform.SetAsLastSibling();
            endingRoot.SetActive(true);
        }
    }

    /// <summary>Forwards a left click on this graphic.</summary>
    public class ClickRelay : MonoBehaviour, IPointerClickHandler
    {
        public Action onClick;
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) onClick?.Invoke(); }
    }
}
