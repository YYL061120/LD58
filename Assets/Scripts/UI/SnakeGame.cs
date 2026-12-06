using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DebtJam.UI
{
    /// <summary>
    /// The easter egg behind the little face in the desk monitor's taskbar: snake in a desktop window, with that same
    /// face for every segment and coins for food. It costs no time. Arrow keys or WASD steer; Esc or the X closes it.
    /// </summary>
    public class SnakeGame : MonoBehaviour
    {
        static SnakeGame I;
        static int closedFrame = -1;
        public static bool IsOpen => I && I.gameObject.activeSelf;
        /// <summary>Open, or closed this frame (so the Esc that closed it does not also open the pause menu).</summary>
        public static bool Blocking => IsOpen || Time.frameCount == closedFrame;

        const int Cols = 16, Rows = 12, Cell = 44;
        const float BoardW = Cols * Cell, BoardH = Rows * Cell;          // 704 x 528
        const float WinW = BoardW + 40, WinH = BoardH + 196;             // frame, title bar, status line
        const float BoardX = 20, BoardY = 132;
        const string BestKey = "snake.best";

        enum State { Ready, Playing, Dying, Over }

        GameUIRoot ui;
        RectTransform window, board, overlay;
        TextMeshProUGUI scoreText, bestText, bigText, subText;
        Image coin;
        Button again;
        Sprite face;
        readonly List<Image> segs = new();
        readonly List<Vector2Int> body = new(), before = new();
        readonly Queue<Vector2Int> turns = new();
        Vector2Int dir, food;
        float stepTime, timer, eatAt = -10;
        int coins, best;
        State state;

        public static void Show(GameUIRoot ui)
        {
            if (!I)
            {
                var rt = UIKit.Fill(ui.Overlay.transform.parent, "Snake");
                I = rt.gameObject.AddComponent<SnakeGame>();
                I.Build(ui);
            }
            I.transform.SetAsLastSibling();
            I.gameObject.SetActive(true);
            I.Open();
        }

        void Build(GameUIRoot root)
        {
            ui = root;
            face = GameArt.UI("egg_face");
            UIKit.FullImg(transform, "Shade", null, new Color(0, 0, 0, 0.82f), raycast: true);

            window = UIKit.Rect(transform, "Window", (GameUIRoot.W - WinW) / 2, (GameUIRoot.H - WinH) / 2, WinW, WinH);
            var frame = UIKit.Img(window, "Frame", null, 0, 0, WinW, WinH, new Color(0.1f, 0.1f, 0.14f, 1f), raycast: true);
            GameArt.Skin(frame, "panel_screen");
            var bar = UIKit.Img(window, "TitleBar", null, 8, 8, WinW - 16, 56, new Color(0.18f, 0.25f, 0.55f));
            GameArt.Skin(bar, "titlebar_blue");
            var icon = UIKit.Img(bar.transform, "Icon", face, 16, 11, 40, 35, Color.white);
            icon.preserveAspect = true;
            UIKit.Text(bar.transform, "Title", "SNAKE.EXE", 68, 0, 400, 56, 32, Color.white, TextAlignmentOptions.MidlineLeft);
            var close = UIKit.Button(bar.transform, "Close", "X", WinW - 16 - 60, 6, 52, 44, Close, 30);
            UIKit.Skin(close);

            scoreText = UIKit.Text(window, "Score", "", BoardX + 4, 70, 420, 56, 34, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            bestText = UIKit.Text(window, "Best", "", BoardX + BoardW - 424, 70, 420, 56, 28, new Color(0.65f, 0.68f, 0.8f), TextAlignmentOptions.MidlineRight);

            board = UIKit.Rect(window, "Board", BoardX, BoardY, BoardW, BoardH);
            var bg = UIKit.Img(board, "Bg", null, 0, 0, BoardW, BoardH, new Color(0.11f, 0.17f, 0.2f, 1f));
            var edge = bg.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0, 0, 0, 0.8f);
            edge.effectDistance = new Vector2(4, -4);
            // a faint checkerboard, like the pixel grid of an old LCD
            for (int y = 0; y < Rows; y++)
                for (int x = (y & 1); x < Cols; x += 2)
                    UIKit.Img(board, "Tile", null, x * Cell, y * Cell, Cell, Cell, new Color(0.14f, 0.21f, 0.24f, 1f));

            var cash = GameArt.UI("icon_cash");
            coin = UIKit.Img(board, "Coin", cash, 0, 0, Cell - 6, Cell - 6, cash ? Color.white : UIKit.Gold);
            coin.preserveAspect = true;
            Juice.Center(coin.rectTransform);

            overlay = UIKit.Rect(board, "Message", 0, 0, BoardW, BoardH);
            UIKit.Img(overlay, "Dim", null, 0, 0, BoardW, BoardH, new Color(0, 0, 0, 0.55f));
            bigText = UIKit.Text(overlay, "Big", "", 0, 150, BoardW, 90, 72, Color.white, TextAlignmentOptions.Center);
            subText = UIKit.Text(overlay, "Sub", "", 40, 250, BoardW - 80, 110, 30, new Color(0.85f, 0.86f, 0.92f), TextAlignmentOptions.Center);
            again = UIKit.Button(overlay, "Again", "PLAY AGAIN", BoardW / 2 - 140, 380, 280, 64, Restart, 32);
            UIKit.Skin(again);
            Juice.Center(window);
        }

        void Open()
        {
            best = PlayerPrefs.GetInt(BestKey, 0);
            window.localScale = Vector3.one * 0.6f;
            Juice.Scale(window, 1f, 0.4f, Ease.OutBack);
            ui.Sfx("pop", 0.7f);
            Restart();
        }

        void Restart()
        {
            body.Clear();
            for (int i = 0; i < 3; i++) body.Add(new Vector2Int(5 - i, Rows - 3));   // under the start text
            before.Clear(); before.AddRange(body);
            dir = Vector2Int.right;
            turns.Clear();
            coins = 0;
            stepTime = 0.16f;
            foreach (var seg in segs) seg.color = Color.white;
            timer = 0;
            PlaceFood();
            SetState(State.Ready);
            Draw(1f);
            UpdateScore();
        }

        void SetState(State s)
        {
            state = s;
            overlay.gameObject.SetActive(s != State.Playing);
            again.gameObject.SetActive(s == State.Over);
            if (s == State.Ready)
            {
                bigText.text = Loc.T("SNAKE");
                subText.text = Loc.T("arrow keys or WASD to start\ncollect the cash, dodge the walls and yourself");
            }
            if (s != State.Playing) Juice.PopIn(bigText.transform, 0.5f, 0.35f);
        }

        void UpdateScore()
        {
            scoreText.text = Loc.F("COLLECTED {0}", MoneyManager.Usd(coins * 100));
            bestText.text = Loc.F("BEST {0}", MoneyManager.Usd(best * 100));
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            closedFrame = Time.frameCount;
            ui.Sfx("tick", 0.5f);
            gameObject.SetActive(false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && !DevMenu.Blocking)
            {
                if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
                var want = Vector2Int.zero;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) want = Vector2Int.down;   // rows count downwards
                else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) want = Vector2Int.up;
                else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) want = Vector2Int.left;
                else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) want = Vector2Int.right;
                bool confirm = kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;

                if (state == State.Over && confirm) Restart();
                else if (state == State.Dying) { }
                else if (state == State.Ready && (want != Vector2Int.zero || confirm))
                {
                    if (want != Vector2Int.zero && want != -dir) dir = want;
                    SetState(State.Playing);
                    ui.Sfx("select", 0.6f);
                }
                else if (state == State.Playing && want != Vector2Int.zero && turns.Count < 3)
                {
                    var last = turns.Count > 0 ? LastTurn() : dir;
                    if (want != last && want != -last) turns.Enqueue(want);
                }
            }

            if (state == State.Playing)
            {
                timer += Time.unscaledDeltaTime;
                while (timer >= stepTime && state == State.Playing)
                {
                    timer -= stepTime;
                    Step();
                }
            }
            Draw(state == State.Playing ? Mathf.Clamp01(timer / stepTime) : 1f);
        }

        Vector2Int LastTurn()
        {
            var last = dir;
            foreach (var t in turns) last = t;
            return last;
        }

        void Step()
        {
            if (turns.Count > 0) dir = turns.Dequeue();
            var next = body[0] + dir;
            bool eats = next == food;
            bool wall = next.x < 0 || next.y < 0 || next.x >= Cols || next.y >= Rows;
            // the tail moves out of the way this step, unless the snake is growing
            int checkTo = eats ? body.Count : body.Count - 1;
            bool self = false;
            for (int i = 0; i < checkTo && !self; i++) self = body[i] == next;
            if (wall || self) { StartCoroutine(GameOver()); return; }

            // segment i slides from where segment i was to where segment i-1 was
            before.Clear(); before.AddRange(body);
            body.Insert(0, next);
            if (eats)
            {
                before.Add(before[before.Count - 1]);             // the new tail segment appears where the old tail was
                coins++;
                stepTime = Mathf.Max(0.075f, stepTime - 0.005f);
                eatAt = Time.unscaledTime;
                ui.Blip(1.4f + Mathf.Min(coins, 20) * 0.03f, 0.3f, "coin");
                Juice.Punch(scoreText.transform, 0.15f, 0.3f);
                FloatText("+$100", next);
                PlaceFood();
                UpdateScore();
            }
            else body.RemoveAt(body.Count - 1);
            ui.Blip(0.9f + (coins % 4) * 0.05f, 0.05f);
        }

        void PlaceFood()
        {
            var free = new List<Vector2Int>();
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < Cols; x++)
                {
                    var p = new Vector2Int(x, y);
                    if (!body.Contains(p)) free.Add(p);
                }
            food = free.Count > 0 ? free[Random.Range(0, free.Count)] : body[0];
            coin.rectTransform.anchoredPosition = CellCentre(food);
            Juice.PopIn(coin.transform, 0.2f, 0.35f);
        }

        static Vector2 CellCentre(Vector2 cell) => new(cell.x * Cell + Cell / 2f, -(cell.y * Cell + Cell / 2f));

        /// <summary>Lays the segments out, each sliding from its last cell to its new one (k = 0..1 of the step).</summary>
        void Draw(float k)
        {
            while (segs.Count < body.Count)
            {
                var img = UIKit.Img(board, "Seg", face, 0, 0, 40, 35, face ? Color.white : new Color(0.98f, 0.92f, 0.85f));
                Juice.Center(img.rectTransform);
                segs.Add(img);
            }
            float t = Time.unscaledTime;
            for (int i = 0; i < segs.Count; i++)
            {
                var img = segs[i];
                bool on = i < body.Count;
                img.gameObject.SetActive(on);
                if (!on) continue;
                Vector2 from = i < before.Count ? (Vector2)before[i] : body[i];
                var p = CellCentre(Vector2.Lerp(from, body[i], Ease.OutQuad(k)));
                img.rectTransform.anchoredPosition = new Vector2(Mathf.Round(p.x / 2) * 2, Mathf.Round(p.y / 2) * 2);
                // a gulp travels down the body after each coin; every segment wobbles a little
                float wave = Mathf.Max(0, 1 - Mathf.Abs((t - eatAt) * 14f - i)) * 0.35f;
                float s = (i == 0 ? 1.18f : 1f) + wave;
                if (state == State.Dying || state == State.Over) continue;   // the game-over routine owns the scale then
                img.transform.localScale = Vector3.one * s;
                img.transform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 7f + i * 0.8f) * (i == 0 ? 4f : 7f));
            }
            if (body.Count > 0 && segs.Count > 0) segs[0].transform.SetAsLastSibling();
            overlay.SetAsLastSibling();
            coin.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 3f) * 8f);
        }

        void FloatText(string text, Vector2Int cell)
        {
            var p = CellCentre(cell);
            var tx = UIKit.Text(board, "Float", text, 0, 0, 160, 40, 28, UIKit.Gold, TextAlignmentOptions.Center);
            var rt = tx.rectTransform;
            rt.anchoredPosition = p + new Vector2(-80, 20);
            Vector2 start = rt.anchoredPosition;
            Juice.Run(Juice.Tween(0.8f, k =>
            {
                if (!tx) return;
                rt.anchoredPosition = start + new Vector2(0, 46 * k);
                tx.alpha = 1 - k * k;
                if (k >= 1) Destroy(tx.gameObject);
            }, Ease.OutCubic));
        }

        IEnumerator GameOver()
        {
            state = State.Dying;
            ui.Sfx("error", 0.7f);
            Juice.Shake(window, 16f, 0.4f);
            bool record = coins > best;
            if (record) { best = coins; PlayerPrefs.SetInt(BestKey, best); PlayerPrefs.Save(); }
            UpdateScore();
            // the segments pop one after another, head first
            for (int i = 0; i < body.Count && i < segs.Count; i++)
            {
                var img = segs[i];
                img.color = new Color(1f, 0.55f, 0.55f);
                Juice.Punch(img.transform, 0.5f, 0.3f);
                ui.Blip(1.2f - i * 0.02f, 0.12f);
                yield return new WaitForSecondsRealtime(0.035f);
            }
            yield return new WaitForSecondsRealtime(0.25f);
            foreach (var s in segs) s.color = Color.white;
            bigText.text = Loc.T(record && coins > 0 ? "NEW RECORD!" : "GAME OVER");
            subText.text = Loc.F("you collected {0}\nEnter to play again, Esc to close", MoneyManager.Usd(coins * 100));
            SetState(State.Over);
            if (record && coins > 0) ui.Sfx("cash", 0.7f);
        }

        void OnDisable()
        {
            StopAllCoroutines();
            if (state == State.Playing || state == State.Dying) state = State.Ready;
        }
    }
}
