using System;
using System.IO;
using UnityEngine;

namespace RoomBattle
{
    internal sealed class RoomLoadDiagnostics : IDisposable
    {
        private string _path;

        public RoomLoadDiagnostics()
        {
            _path = Path.Combine(Application.persistentDataPath, "room-diagnostics.log");
            try
            {
                File.WriteAllText(_path, $"{DateTime.UtcNow:O} Room diagnostics {Application.version}\n");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _path = null;
                Debug.LogWarning($"ROOM_BATTLE_DIAG: log file unavailable: {exception.Message}");
            }
            Application.logMessageReceived += OnLog;
        }

        public static bool RequestedAtLaunch()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            return intent != null && intent.Call<bool>("getBooleanExtra", "room_battle_diagnostics", false);
#else
            return false;
#endif
        }

        public void Record(string message)
        {
            Debug.Log($"ROOM_BATTLE_DIAG: {message}");
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (_path == null || (!message.StartsWith("ROOM_BATTLE", StringComparison.Ordinal) &&
                !message.StartsWith("MRUK", StringComparison.Ordinal) && type != LogType.Exception)) return;
            try
            {
                File.AppendAllText(_path, $"{DateTime.UtcNow:O} [{type}] {message}\n");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _path = null;
            }
        }

        public void Dispose() => Application.logMessageReceived -= OnLog;
    }
}
