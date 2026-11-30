using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GamelanRhythm
{
    /// <summary>One persistent music source shared by the menu and authored UI stages.</summary>
    public sealed class BackgroundAudio : MonoBehaviour
    {
        static BackgroundAudio instance;
        AudioSource music;
        AudioSource effects;
        Coroutine transition;
        AudioClip buttonClip;
        float buttonVolume = 1f;
        readonly HashSet<Button> boundButtons = new HashSet<Button>();
        const float FadeDuration = 0.35f;

        static BackgroundAudio GetOrCreate()
        {
            if (instance != null) return instance;
            var host = new GameObject("Background Audio");
            instance = host.AddComponent<BackgroundAudio>();
            DontDestroyOnLoad(host);
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            music = gameObject.AddComponent<AudioSource>();
            effects = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;
            effects.playOnAwake = false;
            effects.spatialBlend = 0f;
            SceneManager.sceneLoaded += OnSceneLoaded;
            BindButtonsInScene();
        }

        void OnDestroy()
        {
            if (instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            boundButtons.RemoveWhere(button => button == null);
            StartCoroutine(BindButtonsAfterSceneLoad());
        }

        IEnumerator BindButtonsAfterSceneLoad()
        {
            yield return null;
            BindButtonsInScene();
        }

        public static void ConfigureButtonSound(AudioClip clip, float volume = 1f)
        {
            var audio = GetOrCreate();
            audio.buttonClip = clip;
            audio.buttonVolume = volume;
            if (clip != null) clip.LoadAudioData();
            audio.BindButtonsInScene();
        }

        void BindButtonsInScene()
        {
            if (buttonClip == null) return;
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (button == null) continue;
                if (IsPlayerNoteButton(button))
                {
                    if (boundButtons.Remove(button))
                        button.onClick.RemoveListener(PlayConfiguredButtonSound);
                    continue;
                }
                if (boundButtons.Add(button)) button.onClick.AddListener(PlayConfiguredButtonSound);
            }
        }

        static bool IsPlayerNoteButton(Button button)
        {
            for (Transform parent = button.transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.name == "Player 1" || parent.name == "Player 2")
                    return true;
            }
            return false;
        }

        void PlayConfiguredButtonSound()
        {
            if (buttonClip != null && effects != null)
                effects.PlayOneShot(buttonClip, buttonVolume);
        }

        public static void PlayMusic(AudioClip clip, bool loop = true)
        {
            var audio = GetOrCreate();
            if (audio.music.clip == clip && audio.music.isPlaying)
            {
                audio.music.loop = loop;
                return;
            }
            if (audio.transition != null) audio.StopCoroutine(audio.transition);
            audio.transition = audio.StartCoroutine(audio.ChangeMusic(clip, loop));
        }

        public static void StopMusic()
        {
            if (instance == null || instance.music == null) return;
            if (instance.transition != null) instance.StopCoroutine(instance.transition);
            instance.transition = instance.StartCoroutine(instance.ChangeMusic(null, false));
        }

        public static void StopMusicImmediately()
        {
            if (instance == null || instance.music == null) return;
            if (instance.transition != null) instance.StopCoroutine(instance.transition);
            instance.transition = null;
            instance.music.Stop();
            instance.music.clip = null;
            instance.music.volume = 1f;
        }

        public static void PlayOneShot(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            var audio = GetOrCreate();
            clip.LoadAudioData();
            audio.effects.PlayOneShot(clip, volume);
        }

        IEnumerator ChangeMusic(AudioClip next, bool loop)
        {
            float start = music.volume;
            float elapsed = 0f;
            while (elapsed < FadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                music.volume = Mathf.Lerp(start, 0f, elapsed / FadeDuration);
                yield return null;
            }

            music.Stop();
            music.clip = next;
            if (next != null)
            {
                music.loop = loop;
                music.volume = 0f;
                music.Play();
                elapsed = 0f;
                while (elapsed < FadeDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    music.volume = Mathf.Lerp(0f, 1f, elapsed / FadeDuration);
                    yield return null;
                }
                music.volume = 1f;
            }
            transition = null;
        }
    }
}
