using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoomMR.Stress
{
    public sealed class ConsecutiveMatches
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator HundredMatchesThousandShots()
        {
            var run = new PlayMode.BattleTests();
            float old = Time.captureDeltaTime;
            yield return run.Setup();
            try
            {
                Time.captureDeltaTime = 0.1f;
                yield return run.ShootingSeries(100);
            }
            finally
            {
                Time.timeScale = 1;
                Time.captureDeltaTime = old;
            }
            yield return run.Cleanup();
        }
    }
}
