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
        [Header("Staging")]
        public AudioClip door, whoosh, snap, keyboard;
        public AudioClip ambFactory, ambApartment;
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

        AudioSource sfx, music, blip, amb;
        AudioClip ambWant;
        float lastHover, lastBlip;
        RectTransform shaker;
        [Range(0, 1)] public float ambienceVolume = 0.35f;

        public static GameUIRoot I { get; private set; }

        public void Build(GameFlow flow)
        {
            I = this;
            musicVolume = PlayerPrefs.GetFloat("vol.music", musicVolume);
            sfxVolume = PlayerPrefs.GetFloat("vol.sfx", sfxVolume);
            UIKit.Font = art.font;
            UIKit.OnClickSound = () => Sfx("click", 0.7f);
            UIKit.OnHoverSound = () => { if (Time.unscaledTime - lastHover > 0.05f) { lastHover = Time.unscaledTime; Sfx("tick", 0.35f); } };

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false; music.loop = true; music.volume = musicVolume;
            blip = gameObject.AddComponent<AudioSource>();
            blip.playOnAwake = false;
            amb = gameObject.AddComponent<AudioSource>();
            amb.playOnAwake = false; amb.loop = true; amb.volume = 0;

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
            // everything sits on a child of the stage, so a screen shake moves the picture inside the black frame
            shaker = UIKit.Fill(Stage, "Shaker");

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
            var rt = UIKit.Fill(shaker, name);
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

        /// <summary>Plays a sound by key: the hand-picked clips first, then generated ones in Resources/Gen/Audio.</summary>
        public void Sfx(string key, float volume = 1f)
        {
            var clip = Clip(key);
            if (clip) Play(clip, volume);
        }

        public AudioClip Clip(string key)
        {
            switch ((key ?? "").ToLowerInvariant())
            {
                case "ring": return sounds.phoneRing;
                case "pickup": return sounds.phonePickup;
                case "unreachable": return sounds.phoneUnavailable;
                case "sms": return sounds.msgReceive;
                case "send": return sounds.msgSend;
                case "door": return sounds.door ? sounds.door : GameArt.Sound("door");
                case "whoosh": return sounds.whoosh ? sounds.whoosh : sounds.car;
                case "snap": return sounds.snap;
                case "keyboard": return sounds.keyboard;
                case "success": return sounds.collect;
                case "fail": return sounds.deadEnd;
                case "day": return sounds.dayChange;
                case "click": return GameArt.Sound("click") ? GameArt.Sound("click") : sounds.click;
                case "tick": return GameArt.Sound("tick") ? GameArt.Sound("tick") : sounds.hover;
            }
            return GameArt.SoundTurn(key);
        }

        /// <summary>One typewriter blip. Pitch gives each speaker a voice; calls closer than 45 ms are dropped.</summary>
        public void Blip(float pitch, float volume = 0.22f, string key = "blip")
        {
            if (!blip || Time.unscaledTime - lastBlip < 0.045f) return;
            var clip = GameArt.Sound(key);
            if (!clip) return;
            lastBlip = Time.unscaledTime;
            blip.pitch = pitch * UnityEngine.Random.Range(0.96f, 1.04f);
            blip.PlayOneShot(clip, volume * sfxVolume);
        }

        /// <summary>Loops a background sound under scenes, crossfading from the current one. Null fades out.</summary>
        public void Ambience(AudioClip clip)
        {
            if (!amb || ambWant == clip) return;
            ambWant = clip;
            StopCoroutine(nameof(AmbienceRoutine));
            StartCoroutine(nameof(AmbienceRoutine));
        }

        System.Collections.IEnumerator AmbienceRoutine()
        {
            for (float v = amb.volume; v > 0.001f && amb.clip != ambWant; v -= Time.unscaledDeltaTime * 0.8f) { amb.volume = v; yield return null; }
            if (amb.clip != ambWant)
            {
                amb.Stop();
                amb.clip = ambWant;
                if (ambWant) amb.Play();
            }
            float target = ambWant ? ambienceVolume * sfxVolume : 0;
            while (Mathf.Abs(amb.volume - target) > 0.01f) { amb.volume = Mathf.MoveTowards(amb.volume, target, Time.unscaledDeltaTime * 0.6f); yield return null; }
            amb.volume = target;
        }

        /// <summary>Shakes the whole picture.</summary>
        public void Shake(float amplitude = 16f, float duration = 0.35f) => Juice.Shake(shaker, amplitude, duration);

        public void SetVolumes(float musicV, float sfxV)
        {
            musicVolume = musicV; sfxVolume = sfxV;
            if (music) music.volume = musicVolume;
            if (amb && ambWant) amb.volume = ambienceVolume * sfxVolume;
            PlayerPrefs.SetFloat("vol.music", musicV);
            PlayerPrefs.SetFloat("vol.sfx", sfxV);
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

        /// <summary>Fades the music out and stops it (the boss's video call plays over silence).</summary>
        public void FadeOutMusic(float seconds)
        {
            if (!music || !music.isPlaying) return;
            StopCoroutine(nameof(FadeOutRoutine));
            StartCoroutine(nameof(FadeOutRoutine), seconds);
        }

        System.Collections.IEnumerator FadeOutRoutine(float seconds)
        {
            float from = music.volume;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                music.volume = from * (1 - t / seconds);
                yield return null;
            }
            music.Stop();
            music.volume = musicVolume;
        }
    }
}
