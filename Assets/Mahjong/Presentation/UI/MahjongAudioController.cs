using System.Collections;
using System.Collections.Generic;
using Mahjong.Core.Domain;
using Mahjong.GameFlow;
using Mahjong.Variants;
using UnityEngine;

namespace Mahjong.Presentation.UI
{
    /// <summary>Plays soft table effects and serializes voice announcements so they stay intelligible.</summary>
    public sealed class MahjongAudioController : MonoBehaviour
    {
        private const string AudioRoot = "UI/Audio/";

        private readonly Queue<QueuedAnnouncement> announcementQueue = new Queue<QueuedAnnouncement>();
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private AudioSource uiSource;
        private AudioSource tableSource;
        private AudioSource announcementSource;
        private AudioSource backgroundSource;
        private Coroutine announcementRoutine;
        private AudioClip selectClip;
        private AudioClip pushTileClip;
        private AudioClip drawTileClip;
        private AudioClip startClip;
        private AudioClip roundEndClip;
        private AudioClip backgroundMusicClip;
        private Seat humanSeat;
        private float masterVolume = .8f;
        private float currentAnnouncementScale = 1f;
        private bool voiceEnabled = true;
        private string variantVoiceRoot = string.Empty;

        public void Initialize(float volume, bool enableVoice, Seat playerSeat, string voiceResourceRoot)
        {
            humanSeat = playerSeat;
            variantVoiceRoot = NormalizeRoot(voiceResourceRoot);
            EnsureAudioListener();
            uiSource = CreateSource(160);
            tableSource = CreateSource(128);
            announcementSource = CreateSource(96);
            backgroundSource = CreateSource(256);
            selectClip = Load(AudioRoot + "select");
            pushTileClip = Load(AudioRoot + "Cues/push_tile") ?? Load(AudioRoot + "discard");
            drawTileClip = Load(AudioRoot + "Cues/turn");
            startClip = Load(AudioRoot + "Cues/start");
            roundEndClip = Load(AudioRoot + "Cues/round_end");
            backgroundMusicClip = Load(AudioRoot + "BGM/Jankis_Lair_full");
            PreloadVoices();
            voiceEnabled = enableVoice;
            SetMasterVolume(volume);
            StartBackgroundMusic();
        }

        public void SetVariantVoiceRoot(string voiceResourceRoot)
        {
            string normalized = NormalizeRoot(voiceResourceRoot);
            if (variantVoiceRoot == normalized) return;
            variantVoiceRoot = normalized;
            StopAnnouncements();
            PreloadVoices();
        }

        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            if (uiSource == null) return;
            uiSource.volume = masterVolume;
            tableSource.volume = masterVolume;
            announcementSource.volume = masterVolume * currentAnnouncementScale;
            backgroundSource.volume = masterVolume * .16f;
            if (masterVolume <= .001f) StopForegroundAudio();
        }

        public void SetVoiceEnabled(bool enabled)
        {
            voiceEnabled = enabled;
            if (!voiceEnabled) StopAnnouncements();
        }

        public void BeginRound()
        {
            StopForegroundAudio();
            if (CanPlay(startClip)) tableSource.PlayOneShot(startClip, .36f);
        }

        private void StopForegroundAudio()
        {
            uiSource?.Stop();
            tableSource?.Stop();
            StopAnnouncements();
        }

        private void StopAnnouncements()
        {
            announcementQueue.Clear();
            if (announcementRoutine != null)
            {
                StopCoroutine(announcementRoutine);
                announcementRoutine = null;
            }
            announcementSource?.Stop();
        }

        public void PlayUiSelect()
        {
            if (CanPlay(selectClip)) uiSource.PlayOneShot(selectClip, .28f);
        }

        public void PlayStep(RoundFlowStep step)
        {
            if (step == null || masterVolume <= .001f) return;

            if (step.Action.Kind == ActionKind.Discard && step.Action.Tiles.Count > 0)
            {
                if (CanPlay(pushTileClip)) tableSource.PlayOneShot(pushTileClip, .34f);
                EnqueueVoice(TileVoice(step.Seat, step.Action.Tiles[0]), .68f, .04f);
            }

            foreach (DomainEvent domainEvent in step.Events)
            {
                if (domainEvent.Kind == DomainEventKind.TileDrawn ||
                    domainEvent.Kind == DomainEventKind.ReplacementTileDrawn)
                {
                    if (CanPlay(drawTileClip)) tableSource.PlayOneShot(drawTileClip, .32f);
                }
                else if (domainEvent.Kind == DomainEventKind.PengDeclared && domainEvent.Seat.HasValue)
                    EnqueueVoice(ActionVoice(domainEvent.Seat.Value, "peng"), .58f, .05f);
                else if (domainEvent.Kind == DomainEventKind.KongDeclared && domainEvent.Seat.HasValue)
                    EnqueueVoice(ActionVoice(domainEvent.Seat.Value, "gang"), .54f, .05f);
                else if (domainEvent.Kind == DomainEventKind.WinDeclared && domainEvent.Seat.HasValue)
                    EnqueueVoice(ActionVoice(domainEvent.Seat.Value,
                        domainEvent.RelatedSeat.HasValue ? "hu" : "zimo"), .60f, .08f);
                else if (domainEvent.Kind == DomainEventKind.RoundEnded)
                    Enqueue(roundEndClip, .30f, 0f);
            }
        }

        private void PreloadVoices()
        {
            string[] genders = { "female", "male" };
            string[] suits = { "wan", "tong", "tiao" };
            foreach (string gender in genders)
            {
                foreach (string suit in suits)
                    for (int rank = 1; rank <= 9; rank++)
                        LoadVoice(gender + "_" + rank + suit);
                LoadVoice(gender + "_peng");
                LoadVoice(gender + "_gang");
                LoadVoice(gender + "_hu");
                LoadVoice(gender + "_zimo");
            }
        }

        private AudioClip TileVoice(Seat seat, Tile tile)
        {
            string suit = tile.Suit == Suit.Characters ? "wan" : tile.Suit == Suit.Dots ? "tong" : "tiao";
            return LoadVoice(Gender(seat) + "_" + tile.Rank + suit);
        }

        private AudioClip ActionVoice(Seat seat, string action) =>
            LoadVoice(Gender(seat) + "_" + action);

        private string Gender(Seat seat) => seat == humanSeat ? "female" : "male";

        private AudioClip LoadVoice(string clipName)
        {
            AudioClip clip = string.IsNullOrEmpty(variantVoiceRoot)
                ? null
                : Load(variantVoiceRoot + "/" + clipName, false);
            return clip ?? Load(MahjongVariantRegistry.DefaultVoiceResourceRoot + "/" + clipName);
        }

        private AudioClip Load(string resourcePath, bool logMissing = true)
        {
            if (clips.TryGetValue(resourcePath, out AudioClip cached)) return cached;
            AudioClip clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null && logMissing) Debug.LogError("Missing Mahjong audio resource: " + resourcePath);
            clips[resourcePath] = clip;
            return clip;
        }

        private static string NormalizeRoot(string resourceRoot) => (resourceRoot ?? string.Empty).Trim('/');

        private void EnsureAudioListener()
        {
            if (FindAnyObjectByType<AudioListener>() != null) return;
            gameObject.AddComponent<AudioListener>();
            Debug.Log("Mahjong audio listener created for the runtime-only UI scene.");
        }

        private void Enqueue(AudioClip clip, float volumeScale, float trailingPause)
        {
            if (!CanPlay(clip)) return;
            announcementQueue.Enqueue(new QueuedAnnouncement(clip, volumeScale, trailingPause));
            if (announcementRoutine == null) announcementRoutine = StartCoroutine(PlayAnnouncementQueue());
        }

        private void EnqueueVoice(AudioClip clip, float volumeScale, float trailingPause)
        {
            if (voiceEnabled) Enqueue(clip, volumeScale, trailingPause);
        }

        private void StartBackgroundMusic()
        {
            if (backgroundMusicClip == null || backgroundSource.isPlaying) return;
            backgroundSource.clip = backgroundMusicClip;
            backgroundSource.loop = true;
            backgroundSource.Play();
        }

        private IEnumerator PlayAnnouncementQueue()
        {
            while (announcementQueue.Count > 0)
            {
                QueuedAnnouncement item = announcementQueue.Dequeue();
                currentAnnouncementScale = item.VolumeScale;
                announcementSource.volume = masterVolume * currentAnnouncementScale;
                announcementSource.clip = item.Clip;
                announcementSource.Play();
                yield return new WaitForSecondsRealtime(item.Clip.length + item.TrailingPause);
            }
            currentAnnouncementScale = 1f;
            announcementSource.clip = null;
            announcementSource.volume = masterVolume;
            announcementRoutine = null;
        }

        private bool CanPlay(AudioClip clip) => clip != null && masterVolume > .001f;

        private AudioSource CreateSource(int priority)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.priority = priority;
            return source;
        }

        private readonly struct QueuedAnnouncement
        {
            public AudioClip Clip { get; }
            public float VolumeScale { get; }
            public float TrailingPause { get; }

            public QueuedAnnouncement(AudioClip clip, float volumeScale, float trailingPause)
            {
                Clip = clip;
                VolumeScale = volumeScale;
                TrailingPause = trailingPause;
            }
        }
    }
}
