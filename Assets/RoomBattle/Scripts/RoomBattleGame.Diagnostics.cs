using UnityEngine;
using UnityEngine.Profiling;

namespace RoomBattle
{
    public sealed partial class RoomBattleGame
    {
        private static readonly string[] QualityNames = { "Performance", "Balanced", "Quality", "PCVR Ultra" };
        private int _quality = 1;
        private TextMesh _readout;
        private int _frameCount;
        private double _sampleAt, _lastCutMs, _lastGenerationMs;
        private readonly FrameTiming[] _frameTiming = new FrameTiming[1];

        private void UpdateDiagnostics()
        {
            if (!_debug)
            {
                if (_readout && _readout.gameObject.activeSelf) _readout.gameObject.SetActive(false);
                return;
            }
            if (!_readout)
            {
                _readout = new GameObject("CATS ARMAGEDON · Profiler").AddComponent<TextMesh>();
                _readout.transform.SetParent(_status.transform,false);
                _readout.transform.localPosition = new Vector3(-0.41f,-0.16f,0f);
                _readout.anchor = TextAnchor.UpperLeft;
                _readout.fontSize = 42;
                _readout.characterSize = 0.0045f;
                _readout.color = new Color(0.65f,1f,0.89f);
            }
            if (!_readout.gameObject.activeSelf) _readout.gameObject.SetActive(true);
            _frameCount++;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - _sampleAt < 1.0) return;
            var fps = _frameCount/(now-_sampleAt);
            _sampleAt = now;
            _frameCount = 0;
            FrameTimingManager.CaptureFrameTimings();
            var hasFrame = FrameTimingManager.GetLatestTimings(1,_frameTiming)>0;
            string Ms(double value) => hasFrame && value>0 ? $"{value:F1}" : "—";
            int chunks=0, alive=0, particles=0;
            foreach (var f in _fighters) if (f && !f.Removed) alive++;
            foreach (var l in _lanes) if (l && l.isActiveAndEnabled) chunks += l.Relief?.Chunks ?? 0;
            foreach (var system in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                particles += system.particleCount;
            int bodies = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Length;
            _readout.text = $"{fps:F0} FPS · CPU {Ms(_frameTiming[0].cpuFrameTime)} · GPU {Ms(_frameTiming[0].gpuFrameTime)} мс\n"+
                $"Unity {Profiler.GetTotalAllocatedMemoryLong()/1048576} МБ · GC {Profiler.GetMonoUsedSizeLong()/1048576} МБ\n"+
                $"Бойцы {alive} · снаряды {BattleProjectile.Count} · тела {bodies} · частицы {particles}\n"+
                $"Чанки {chunks} · взрыв {_lastCutMs:F2} мс · карта {_lastGenerationMs:F0} мс\n"+
                $"{_phase} · ход {_turnCount} · ИИ {(!HumanTurn && _active ? _bot.Checked.ToString() : "—")}";
        }

        private float AimInterval => _quality switch { 0=>0.067f, 1=>0.04f, 2=>0.028f, _=>0.016f };
        private int QualityCount => Application.platform == RuntimePlatform.Android ? 3 : 4;
        private void ApplyQuality()
        {
            QualitySettings.antiAliasing = _quality switch { 0=>2, 3=>8, _=>4 };
            QualitySettings.shadowDistance = _quality switch { 0=>4, 1=>8, 2=>10, _=>16 };
        }
    }
}
