using UnityEngine;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private enum Cue { Danger, Miss, Hit, Victory, Defeat, Wave }
        private static readonly string[,] Phrases =
        {
            { "Каска дома осталась!", "I left my helmet at home!" },
            { "Это был салют.", "That was a firework." },
            { "Доставка точно в цель!", "Special delivery!" },
            { "Стол теперь наш!", "We own the table!" },
            { "Ухожу в компост…", "Back to the compost…" },
            { "Ого, какой большой!", "Whoa! You're huge!" }
        };
        private int _language, _speechIndex;
        private TextMesh _caption;
        private AudioSource _speaker;
        private readonly AudioClip[,] _lines = new AudioClip[Phrases.GetLength(0), Phrases.GetLength(1)];
        private float _captionUntil, _nextAmbientLine;
        private bool _fired;
        private int _scoreAtStart;

        private void Say(Cue cue, Vector3 position, BattleFighter speaker=null)
        {
            if (_language == 2) return;
            if (cue is Cue.Danger or Cue.Wave)
            {
                if (_captionUntil > Time.unscaledTime || _nextAmbientLine > Time.unscaledTime) return;
                _nextAmbientLine = Time.unscaledTime + 6f;
            }
            if (!_caption)
            {
                _caption = new GameObject("Battle caption").AddComponent<TextMesh>();
                _caption.anchor = TextAnchor.MiddleCenter;
                _caption.fontSize = 42;
                _caption.characterSize = 0.006f;
                _caption.color = new Color(1f,0.93f,0.65f);
                _caption.GetComponent<Renderer>().sortingOrder = 24;
                _speaker = _caption.gameObject.AddComponent<AudioSource>();
                _speaker.playOnAwake = false;
                _speaker.spatialBlend = 1f;
                _speaker.dopplerLevel = 0f;
                _speaker.rolloffMode = AudioRolloffMode.Linear;
                _speaker.minDistance = 0.6f;
                _speaker.maxDistance = 10f;
            }
            bool personal = cue==Cue.Wave && _language==0 && speaker;
            _caption.text = personal ? speaker.Cat.line_ru : Phrases[(int)cue,_language];
            _caption.transform.position = position + Vector3.up*0.285f;
            _caption.gameObject.SetActive(true);
            _speaker.Stop();
            float visible = 1.55f;
            if (!personal && _speechIndex > 0 && BattleAudio.Volume > 0)
            {
                ref var clip = ref _lines[(int)cue, _language];
                if (!clip) clip = Resources.Load<AudioClip>((_language == 0 ? "Voices/ru/" : "Voices/en/") + cue);
                if (clip)
                {
                    _speaker.volume = BattleAudio.Volume * _speechIndex * 0.25f;
                    _speaker.clip = clip;
                    _speaker.Play();
                    visible = Mathf.Max(visible,clip.length + 0.1f);
                }
            }
            _captionUntil = Time.unscaledTime + visible;
            FaceCaption();
        }

        private void FaceCaption()
        {
            if (!_caption || !_caption.gameObject.activeSelf) return;
            if (_captionUntil<=Time.unscaledTime || _language==2)
            {
                _caption.gameObject.SetActive(false);
                return;
            }
            var eye = RoomBattleArt.View;
            if (eye)
            {
                var delta = _caption.transform.position-eye.transform.position;
                if (delta.sqrMagnitude>0.01f) _caption.transform.rotation = Quaternion.LookRotation(delta,eye.transform.up);
                _caption.transform.localScale = Vector3.one * Mathf.Clamp(delta.magnitude*0.44f,0.48f,1.4f);
            }
        }
    }
}
