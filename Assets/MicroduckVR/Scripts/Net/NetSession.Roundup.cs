using MicroduckVR.Games;
using Unity.Netcode;
using UnityEngine;
using Mode = MicroduckVR.Core.CoopMode;

namespace MicroduckVR.Net
{
    public partial class NetSession
    {
        // ================================================================== roundup: the host runs the round, the joining PC mirrors it
        const float RoundupRate = 1f / 5f;                 // clock and count updates per second
        float roundupT;

        void HookRoundup() { RoundupGame.RoundStarted += OnRoundupStarted; RoundupGame.RoundEnded += OnRoundupEnded; }
        void UnhookRoundup() { RoundupGame.RoundStarted -= OnRoundupStarted; RoundupGame.RoundEnded -= OnRoundupEnded; }

        void OnRoundupStarted() { if (mode == Mode.Hosting && PeerReady) SendRoundupStart(); }

        void OnRoundupEnded(float score)
        {
            if (mode != Mode.Hosting || !PeerReady) return;
            var w = Begin(NetMsg.RoundupEnd);
            w.WriteValueSafe(RoundupGame.Elapsed); w.WriteValueSafe(RoundupGame.ContainedSeconds); w.WriteValueSafe(RoundupGame.LastRoundCompleted);
            Send(w, true);
        }

        /// <summary>Hosting PC: the round's settings and its flock (by duck name, in order).</summary>
        void SendRoundupStart()
        {
            var w = Begin(NetMsg.RoundupStart);
            w.WriteValueSafe(RoundupGame.Duration); w.WriteValueSafe(RoundupGame.TimerShown); w.WriteValueSafe(RoundupGame.Elapsed);
            w.WriteValueSafe(RoundupGame.PondCentre); w.WriteValueSafe(RoundupGame.PondRadius); w.WriteValueSafe(RoundupGame.ArenaRadius);
            var f = RoundupGame.Flock;
            w.WriteValueSafe((ushort)f.Count);
            for (int i = 0; i < f.Count; i++) w.WriteValueSafe(f[i] != null ? f[i].gameObject.name : "");
            Send(w, true);
        }

        /// <summary>Hosting PC: a player joined while a round is on; they get it too.</summary>
        void RoundupHostBegin() { if (RoundupGame.Active) SendRoundupStart(); }

        /// <summary>Hosting PC: the clock, the time with every duck in, and whether they all are, 5 times a second.</summary>
        void RoundupHostTick(float dt)
        {
            if (!RoundupGame.Active) { roundupT = 0f; return; }
            roundupT -= dt; if (roundupT > 0f) return;
            roundupT += RoundupRate; if (roundupT < 0f) roundupT = 0f;
            var w = Begin(NetMsg.RoundupState);
            w.WriteValueSafe(RoundupGame.Elapsed); w.WriteValueSafe(RoundupGame.ContainedSeconds); w.WriteValueSafe(RoundupGame.AllInside);
            Send(w, false);
        }

        void OnRoundupStart(ref FastBufferReader r)
        {
            r.ReadValueSafe(out float seconds); r.ReadValueSafe(out bool showTimer); r.ReadValueSafe(out float elapsed);
            r.ReadValueSafe(out Vector3 centre); r.ReadValueSafe(out float pondRadius); r.ReadValueSafe(out float arenaRadius);
            r.ReadValueSafe(out ushort n);
            var names = new string[n];
            for (int i = 0; i < n; i++) r.ReadValueSafe(out names[i]);
            RoundupGame.MirrorStart(seconds, showTimer, elapsed, centre, pondRadius, arenaRadius, names);
        }

        void OnRoundupState(ref FastBufferReader r)
        {
            r.ReadValueSafe(out float elapsed); r.ReadValueSafe(out float contained); r.ReadValueSafe(out bool allInside);
            RoundupGame.MirrorState(elapsed, contained, allInside);
        }

        void OnRoundupEnd(ref FastBufferReader r)
        {
            r.ReadValueSafe(out float elapsed); r.ReadValueSafe(out float contained); r.ReadValueSafe(out bool completed);
            RoundupGame.MirrorEnd(elapsed, contained, completed);
        }
    }
}
