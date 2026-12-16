using UnityEngine;

namespace PortalShift
{
    [RequireComponent(typeof(AudioSource))]
    sealed class Feedback : MonoBehaviour
    {
        AudioSource source, interfaceSource;
        public float Volume { set { source.volume = interfaceSource.volume = value; } }
        public void MenuClick() => interfaceSource.PlayOneShot(action, .38f);
        public void StopEffects() => source.Stop();
        public void Pause(bool paused)
        {
            if (paused) source.Pause();
            else source.UnPause();
        }

        AudioClip action, powered, finished, bridge, lost;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            interfaceSource = gameObject.AddComponent<AudioSource>();
            interfaceSource.playOnAwake = false;
            source.playOnAwake = false;
            source.spatialBlend = 0;
            action = Tone("Snap", .08f, 520, 390);
            bridge = Tone("Bridge powered", .30f, 262, 392);
            lost = Tone("Bridge power lost", .19f, 392, 196);
            powered = Tone("Route powered", .28f, 392, 659);
            finished = Tone("Exit reached", .34f, 523, 784);
        }

        public void Snap() => source.PlayOneShot(action, .3f);
        public void Bridge(bool on) => source.PlayOneShot(on ? bridge : lost, .45f);
        public void Powered() => source.PlayOneShot(powered, .45f);
        public void Finished() => source.PlayOneShot(finished, .45f);

        static AudioClip Tone(string title, float seconds, float start, float end)
        {
            const int sampleRate = 24000;
            var samples = new float[Mathf.RoundToInt(seconds * sampleRate)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float progress = (float)i / (samples.Length - 1);
                phase += Mathf.Lerp(start, end, progress) * (2 * Mathf.PI / sampleRate);
                float envelope = Mathf.Min(1, progress * 24) * Mathf.Pow(1 - progress, 2);
                samples[i] = Mathf.Sin(phase) * envelope * .25f;
            }
            var clip = AudioClip.Create(title, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void OnDestroy()
        {
            Destroy(action);
            Destroy(powered);
            Destroy(bridge);
            Destroy(lost);
            Destroy(finished);
        }
    }
}
