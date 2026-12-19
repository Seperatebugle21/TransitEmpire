using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// All game audio is synthesised at runtime: short SFX are rendered once at boot (on a worker
    /// thread) into AudioClips, while the generative score and ambience stream forever through
    /// PCM reader callbacks, so the soundtrack never loops audibly and costs no disk space.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const int SfxVoices = 8;
        private const int StreamSeconds = 30;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        private AudioSource[] _voices;
        private int _nextVoice;
        private AudioSource _music, _ambience;
        private GenerativeMusic _musicGen;
        private AmbienceGenerator _ambienceGen;
        private float _musicVolume = 0.6f, _sfxVolume = 0.8f;
        private float _duck = 1f, _hush = 1f;
        private float _crowdTarget;

        public bool Ready { get; private set; }

        public IEnumerator Initialize(SettingsData settings, int seed)
        {
            _musicVolume = settings.musicVolume;
            _sfxVolume = settings.sfxVolume;
            _voices = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++)
            {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
            }

            Dictionary<string, float[]> rendered = null;
            Task task = Task.Run(() =>
            {
                var result = new Dictionary<string, float[]>();
                foreach (string id in SoundSynth.All) result[id] = SoundSynth.Generate(id);
                rendered = result;
            });
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null) Debug.LogException(task.Exception);
            else
            {
                foreach (KeyValuePair<string, float[]> kv in rendered)
                {
                    AudioClip clip = AudioClip.Create("sfx_" + kv.Key, kv.Value.Length, 1, SoundSynth.SampleRate, false);
                    clip.SetData(kv.Value, 0);
                    _clips[kv.Key] = clip;
                }
            }

            int rate = SoundSynth.SampleRate;
            _musicGen = new GenerativeMusic(rate, (uint)(seed | 1)) { Volume = 1f };
            _ambienceGen = new AmbienceGenerator(rate, (uint)(seed * 7 + 3)) { Volume = 1f };
            _music = CreateStream("music", rate, data => _musicGen.Render(data, 2));
            _ambience = CreateStream("ambience", rate, data => _ambienceGen.Render(data, 2));
            ApplyVolumes();
            _music.Play();
            _ambience.Play();
            Ready = true;
        }

        private AudioSource CreateStream(string name, int rate, AudioClip.PCMReaderCallback reader)
        {
            AudioClip clip = AudioClip.Create(name, rate * StreamSeconds, 2, rate, true, reader);
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            return source;
        }

        public void Play(string id, float volume = 1f, float pitch = 1f)
        {
            if (!Ready || _sfxVolume <= 0.001f || !_clips.TryGetValue(id, out AudioClip clip)) return;
            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(id, out float last) && now - last < 0.06f) return;
            _lastPlayed[id] = now;
            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = pitch * (1f + Random.Range(-0.03f, 0.03f));
            voice.PlayOneShot(clip, volume * _sfxVolume);
        }

        public void SetMusicVolume(float v) { _musicVolume = Mathf.Clamp01(v); ApplyVolumes(); }
        public void SetSfxVolume(float v) { _sfxVolume = Mathf.Clamp01(v); }

        /// <summary>Briefly lowers the music under a big moment (discovery fanfare).</summary>
        public void Duck(float amount, float duration)
        {
            Tweens.To(1f - amount, 1f, duration, d => { _duck = d; ApplyVolumes(); }, Ease.InCubic, owner: this);
        }

        /// <summary>Holds the music and ambience low while a story scene plays (and lets them back up after).</summary>
        public void Hush(bool on)
        {
            Tweens.Kill(_hushOwner);
            Tweens.To(_hush, on ? 0.45f : 1f, on ? 1.2f : 2.5f, h => { _hush = h; ApplyVolumes(); }, Ease.InOutSine, owner: _hushOwner);
        }

        private readonly object _hushOwner = new object();

        /// <summary>0..1 crowd murmur level, set from how busy the shown station is.</summary>
        public void SetCrowd(float level) => _crowdTarget = Mathf.Clamp01(level);

        private void Update()
        {
            if (_ambienceGen == null) return;
            _ambienceGen.Crowd = Mathf.MoveTowards(_ambienceGen.Crowd, _crowdTarget, Time.unscaledDeltaTime * 0.25f);
        }

        private void ApplyVolumes()
        {
            if (_music != null) _music.volume = _musicVolume * 0.75f * _duck * _hush;
            if (_ambience != null) _ambience.volume = _musicVolume * 0.5f * _hush;
        }

        private void OnApplicationPause(bool paused)
        {
            if (!Ready) return;
            if (paused) { _music.Pause(); _ambience.Pause(); }
            else { _music.UnPause(); _ambience.UnPause(); }
        }
    }
}
