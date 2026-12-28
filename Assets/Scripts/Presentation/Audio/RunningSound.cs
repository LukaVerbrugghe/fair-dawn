using UnityEngine;

namespace FairDawn.Presentation.Audio
{
    /// <summary>
    /// The sound of a machine that runs for as long as it runs: a start-up, a loop that lasts any
    /// time, and a stop. Call <see cref="Update"/> every frame; the parts fade into each other.
    /// </summary>
    public sealed class RunningSound
    {
        private const float Blend = 0.4f;     // seconds the loop takes to come up under the start-up's tail
        private const float FadeOut = 0.15f;

        private readonly AudioSource _start, _loop, _stop;
        private readonly float _holdSeconds;
        private float _startLevel, _loopLevel, _stopLevel;
        private float _idle;
        private bool _running;

        /// <param name="owner">Object that carries the audio sources.</param>
        /// <param name="holdSeconds">A pause shorter than this keeps the machine running.</param>
        public RunningSound(GameObject owner, float holdSeconds = 0)
        {
            _holdSeconds = holdSeconds;
            _start = Source(owner, false);
            _loop = Source(owner, true);
            _stop = Source(owner, false);
        }

        private static AudioSource Source(GameObject owner, bool loop)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = 0;
            return source;
        }

        /// <summary><paramref name="start"/> and <paramref name="stop"/> may be null: then only the loop fades in and out.</summary>
        public void Update(bool on, AudioClip start, AudioClip loop, AudioClip stop, float volume, float pitch = 1)
        {
            float dt = Time.deltaTime;
            _idle = on ? 0 : _idle + dt;
            bool run = on || (_running && _idle < _holdSeconds);
            if (run && !_running) Begin(start);
            else if (!run && _running) End(stop);
            _running = run;

            // The loop comes in while the start-up dies away.
            bool looping = run && (!_start.isPlaying || _start.time >= _start.clip.length - Blend);
            if (looping && !_loop.isPlaying && loop != null)
            {
                _loop.clip = loop;
                _loop.Play();
            }
            _loopLevel = Mathf.MoveTowards(_loopLevel, looping ? 1 : 0, dt / (looping ? Blend : FadeOut));
            _startLevel = Mathf.MoveTowards(_startLevel, run ? 1 : 0, run ? 1 : dt / FadeOut);
            _stopLevel = Mathf.MoveTowards(_stopLevel, run ? 0 : 1, run ? dt / FadeOut : 1);

            _start.volume = _startLevel * volume;
            _loop.volume = _loopLevel * volume;
            _stop.volume = _stopLevel * volume;
            _loop.pitch = pitch;
            if (_loopLevel <= 0 && _loop.isPlaying) _loop.Stop();
            if (_startLevel <= 0 && _start.isPlaying) _start.Stop();
            if (_stopLevel <= 0 && _stop.isPlaying) _stop.Stop();
        }

        private void Begin(AudioClip start)
        {
            if (start == null) return;
            _start.clip = start;
            _start.Play();
            _startLevel = 1;
        }

        private void End(AudioClip stop)
        {
            if (stop == null) return;
            _stop.clip = stop;
            _stop.Play();
            _stopLevel = 1;
        }
    }
}
