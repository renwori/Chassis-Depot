using UnityEngine;

namespace PostOffice.Game
{
    public enum Ending { Debts, Routine, Promotion }

    /// <summary>
    /// музыка вне радио: меню, пересборка (1:30), концовки. клипы задаются в инспекторе (по диздоку - треки 1, 5, 6-8).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MusicManager : MonoBehaviour
    {
        public AudioClip menu;
        [Tooltip("музыка во время пересборки (1:30, обстановка накаляется)")]
        public AudioClip repack;
        public AudioClip endingDebts;
        public AudioClip endingRoutine;
        public AudioClip endingPromotion;
        [Tooltip("радио приглушается, пока играет эта музыка")]
        public Radio radio;

        public static MusicManager Instance { get; private set; }
        AudioSource source;

        void Awake()
        {
            Instance = this;
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        public void PlayMenu() => Play(menu, true);
        public void PlayRepack() => Play(repack, false);

        public void PlayEnding(Ending e)
        {
            Play(e == Ending.Debts ? endingDebts : e == Ending.Routine ? endingRoutine : endingPromotion, false);
        }

        public void Stop()
        {
            source.Stop();
            if (radio != null) radio.SetMuted(false);
        }

        void Play(AudioClip clip, bool loop)
        {
            if (clip == null) { Stop(); return; }
            source.clip = clip;
            source.loop = loop;
            source.Play();
            if (radio != null) radio.SetMuted(true);
        }
    }
}
