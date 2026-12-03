using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DebtJam.UI
{
    [Serializable]
    public class UIArt
    {
        public TMP_FontAsset font;
        [Header("Title")]
        public Sprite titleBg;
        public Sprite titleLogo;
        public Sprite titleButton;
        [Header("Desk (full-frame 1440x1080; *Hover are highlight overlays)")]
        public Sprite desk;
        public Sprite deskComputerHover;
        public Sprite deskPhoneHover;
        public Sprite deskKeysHover;
        public Sprite deskPhonePickup;
        [Header("Computer")]
        public Sprite screen;
        public Sprite iconProfileHover;
        public Sprite iconMessageHover;
        public Sprite iconReturnHover;
        public Sprite chatLeft;
        public Sprite chatRight;
        public Sprite chatClose;
        public Sprite profileWindow;
        [Header("Books")]
        public Sprite phoneBook;
        public Sprite addressBook;
        [Header("Story")]
        public Sprite boss;
        public Sprite defaultVisitBg;
    }

    [Serializable]
    public class UISounds
    {
        public AudioClip click, hover;
        public AudioClip msgSend, msgReceive;
        public AudioClip phonePickup, phoneRing, phoneUnavailable;
        public AudioClip car, dayChange, collect, deadEnd;
        public AudioClip bgm, endBad, endNormal;
    }

    /// <summary>
    /// Builds the whole interface at runtime on a fixed 1440x1080 stage (letterboxed to any window)
    /// and gives the views a shared place for art, sound and coroutines.
    /// </summary>
    public class GameUIRoot : MonoBehaviour
    {
        public const float W = 1440, H = 1080;

        public UIArt art = new();
        public UISounds sounds = new();
        [Range(0, 1)] public float musicVolume = 0.35f;
        [Range(0, 1)] public float sfxVolume = 0.8f;

        public RectTransform Stage { get; private set; }
        public DeskView Desk { get; private set; }
        public HudView Hud { get; private set; }
        public ComputerView Computer { get; private set; }
        public PhoneBookView PhoneBook { get; private set; }
        public AddressBookView AddressBook { get; private set; }
        public TalkView Talk { get; private set; }
        public OverlayView Overlay { get; private set; }
        public TitleView Title { get; private set; }

        AudioSource sfx, music;
        float lastHover;

        public void Build(GameFlow flow)
        {
            UIKit.Font = art.font;
            UIKit.OnClickSound = () => Play(sounds.click, 0.6f);
            UIKit.OnHoverSound = () => { if (Time.unscaledTime - lastHover > 0.06f) { lastHover = Time.unscaledTime; Play(sounds.hover, 0.35f); } };

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false; music.loop = true; music.volume = musicVolume;

            EnsureEventSystem();

            var canvasGo = new GameObject("UI Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, H);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<GraphicRaycaster>();

            // black bars around the 4:3 stage
            UIKit.FullImg(canvasGo.transform, "Letterbox", null, Color.black);

            var stageGo = new GameObject("Stage", typeof(RectTransform));
            Stage = (RectTransform)stageGo.transform;
            Stage.SetParent(canvasGo.transform, false);
            Stage.anchorMin = Stage.anchorMax = Stage.pivot = new Vector2(0.5f, 0.5f);
            Stage.sizeDelta = new Vector2(W, H);
            stageGo.AddComponent<RectMask2D>();

            Desk = Make<DeskView>("Desk"); Desk.Build(this, flow);
            Computer = Make<ComputerView>("Computer"); Computer.Build(this, flow);
            PhoneBook = Make<PhoneBookView>("PhoneBook"); PhoneBook.Build(this, flow);
            AddressBook = Make<AddressBookView>("AddressBook"); AddressBook.Build(this, flow);
            Hud = Make<HudView>("HUD"); Hud.Build(this, flow);
            Talk = Make<TalkView>("Talk"); Talk.Build(this);
            Title = Make<TitleView>("Title"); Title.Build(this);
            Overlay = Make<OverlayView>("Overlay"); Overlay.Build(this);

            Computer.gameObject.SetActive(false);
            PhoneBook.gameObject.SetActive(false);
            AddressBook.gameObject.SetActive(false);
            Talk.gameObject.SetActive(false);
            Title.gameObject.SetActive(false);
        }

        T Make<T>(string name) where T : Component
        {
            var rt = UIKit.Fill(Stage, name);
            return rt.gameObject.AddComponent<T>();
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current || FindAnyObjectByType<EventSystem>()) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        public void Play(AudioClip clip, float volume = 1f)
        {
            if (clip && sfx) sfx.PlayOneShot(clip, volume * sfxVolume);
        }

        public void PlayMusic(AudioClip clip, bool loop = true)
        {
            if (!music) return;
            if (music.clip == clip && music.isPlaying) return;
            music.Stop();
            music.clip = clip;
            music.loop = loop;
            if (clip) music.Play();
        }

        public void StopMusic() { if (music) music.Stop(); }
    }
}
