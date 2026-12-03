using System.Collections.Generic;
using MicroduckVR.Core;
using MicroduckVR.Duck;
using MicroduckVR.World;
using UnityEngine;
using UnityEngine.XR;

namespace MicroduckVR.Player
{
    /// <summary>
    /// The player IS this duck. In the duck's-eye view the HMD drives the duck's gaze and the left stick walks towards
    /// where you look; in the third-person view only the right stick turns the duck and the view, and looking round
    /// with your head leaves the duck alone. The procedural legs step; smooth (default) or snap turn on the right
    /// stick; right trigger opens the beak,
    /// letting go on a toy grabs it, squeezing again drops it.
    ///
    /// Comfort: the camera is NOT attached to the head bones. It rides a "virtual eye" above the duck's
    /// ground point at a fixed eye height, with damped vertical motion; real head movement adds on top,
    /// scaled down with the world, for natural parallax. Bows, nods, bobbing and falls never move the view.
    /// The XR Origin is scaled down (default 0.15) so the stereo baseline shrinks and the house reads giant.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(DuckSetup))]
    public class PlayerDuck : MonoBehaviour, ILocalPlayer
    {
        /// <summary>The XR Origin the camera rig sits under.</summary>
        [Header("Rig")]
        public Transform xrOrigin;
        /// <summary>The player's camera.</summary>
        public Camera cam;
        /// <summary>The comfort vignette in front of the camera.</summary>
        public ComfortVignette vignette;

        /// <summary>How the right stick turns the view.</summary>
        [Header("Feel")]
        [Range(0.08f, 0.3f)] public float worldScale = 0.15f;     // XR Origin scale: smaller = bigger world
        public enum TurnMode { Smooth, Snap }
        /// <summary>Smooth turning by default, kept slow (with an eased start and stop) so it stays comfortable; snap is optional.</summary>
        public TurnMode turnMode = TurnMode.Smooth;
        /// <summary>Smooth turn speed at full stick (degrees per second).</summary>
        public float smoothTurnDegPerSec = 60f;
        /// <summary>Snap turn step (degrees).</summary>
        public float snapDegrees = 30f;
        /// <summary>Walking speed multiplier.</summary>
        public float speedScale = 1f;
        /// <summary>The body turns to face where you look past this many degrees.</summary>
        public float bodyFollowDeg = 55f;

        /// <summary>Third-person view (the main view); left stick click or V toggles the duck's-eye view.</summary>
        [Header("Third person")]
        public bool thirdPerson;
        /// <summary>Start every session in the third-person view; the duck's-eye view is the one you switch to.</summary>
        public bool startInThirdPerson = true;
        /// <summary>Camera offset behind and above the duck (duck-scale m).</summary>
        public float thirdBack = 0.42f, thirdUp = 0.2f;
        /// <summary>Follow smoothing (s); the view never rotates by itself.</summary>
        public float thirdLag = 0.25f;
        Vector3 thirdPos, thirdVel; bool thirdSnap = true; float mirrorBlend;

        // what the player has done (the tutorial watches these)
        /// <summary>What the player has done so far (the tutorial watches these).</summary>
        public int SnapCount, ChirpCount, GrabCount, DropCount, ViewToggles; public float Walked, Turned;
        /// <summary>Turn the view (not the duck) to face a heading, in one step.</summary>
        public void FaceView(float yawRad) { if (cam != null) originYaw += Mathf.DeltaAngle(cam.transform.eulerAngles.y, yawRad * Mathf.Rad2Deg); }
        [Range(0f, 1f)] public float vignetteStrength = 0.6f;

        DuckSetup setup;
        DuckBody body;
        CharacterController mover;
        DuckInput input;
        PlayerSkates skates;
        /// <summary>The skates.</summary>
        public PlayerSkates Skates => skates;
        float yaw, yawRate, eyeHeight, eyeY, eyeYVel, vy;
        Vector3 vel, headBaseline;
        bool turnLatched;
        float originYaw, turnVel;
        Grabbable held; float lastYawDeg, regrabWait;
        bool beakWasOpen;
        float chirpT, bedT;

        /// <summary>The player's duck, once it exists.</summary>
        public static PlayerDuck Instance { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; WantFilter = null; FaceButtonsClaimed = 0; }
        /// <summary>Optional filter on the walking target velocity: gets the stick's target (world m/s, y = 0), returns the one to use.
        /// The normal acceleration and turning limits still apply afterwards.</summary>
        public static System.Func<PlayerDuck, Vector3, Vector3> WantFilter;
        /// <summary>The stick's target velocity this frame, before WantFilter (world m/s, y = 0).</summary>
        public Vector3 RawWant { get; private set; }
        /// <summary>The target velocity actually used this frame, after WantFilter.</summary>
        public Vector3 FinalWant { get; private set; }
        /// <summary>Current horizontal velocity (world m/s).</summary>
        public Vector3 Velocity => new Vector3(vel.x, 0f, vel.z);
        /// <summary>While above 0, the A and B buttons do nothing in the game (no chirp, no skates). Callers add 1 and remove 1.</summary>
        public static int FaceButtonsClaimed;
        /// <summary>Lets the layers below the player (comic effects, the lawn) find this duck, in play mode and in edit mode.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        static void RegisterLocalPlayer() { LocalPlayer.Resolve = () => Instance != null ? Instance : null; }
        bool ILocalPlayer.HasBody => Body != null;
        Vector3 ILocalPlayer.BodyPos => Body.Pos;
        Camera ILocalPlayer.Cam => cam;
        bool ILocalPlayer.ThirdPerson => thirdPerson;
        /// <summary>Debug only: when set, the duck walks this world direction at full speed (used by editor tests).</summary>
        public static Vector3? DebugWalk;
        /// <summary>Editor tests and filming: the beak trigger.</summary>
        public static float? DebugBeak;
        /// <summary>Editor tests: chirp once.</summary>
        public static bool DebugChirp;
        /// <summary>Filming: the left stick, read like the real one (relative to the view, any deflection).</summary>
        public static Vector2? DebugMove;
        /// <summary>Filming: the right stick's sideways push (turning), read like the real one.</summary>
        public static float? DebugTurn;
        /// <summary>Filming: the headset's rotation (local to the play space), as a person's head would move it.</summary>
        public static Quaternion? DebugHead;
        /// <summary>The play space's heading (degrees): snap and smooth turns move it; the head turns on top of it.</summary>
        public float ViewYaw => originYaw;
        /// <summary>Walking speed on the floor (m/s).</summary>
        public float Speed => new Vector2(vel.x, vel.z).magnitude;
        /// <summary>The duck's body.</summary>
        public DuckBody Body => body;
        /// <summary>The toy in the beak, or null.</summary>
        public Grabbable Held => held;
        /// <summary>Let go of whatever is in the beak, right now.</summary>
        public void DropHeld() { if (held != null) { held.Release(Vector3.zero); held = null; DropCount++; body.JawStop = 0f; } }

        void Start()
        {
            Instance = this;
            setup = GetComponent<DuckSetup>();
            body = setup.Body; mover = setup.Mover;
            input = new DuckInput(); input.Enable();
            skates = GetComponent<PlayerSkates>(); if (skates == null) skates = gameObject.AddComponent<PlayerSkates>();
            skates.Init(body);
            var lp = GetComponent<MicroduckVR.Games.LaserPointer>(); if (lp == null) lp = gameObject.AddComponent<MicroduckVR.Games.LaserPointer>();
            lp.cam = cam; var bag = GetComponent<BagMenu>(); if (bag != null) lp.rightHand = bag.rightHand;
            if (GetComponent<TutorialCoach>() == null) gameObject.AddComponent<TutorialCoach>().cam = cam;
            // the bedroom mirror and the garage (they also put your saved look on)
            TMPro.TMP_FontAsset fa = null;
            if (bag != null && bag.font != null) fa = TMPro.TMP_FontAsset.CreateFontAsset(bag.font);
            MicroduckVR.Custom.MirrorStation.Ensure(this, fa);
            MicroduckVR.Custom.Garage.Ensure(this, fa);
            yaw = body.Yaw;
            eyeHeight = body.EyePosition.y - body.transform.position.y;
            eyeY = body.transform.position.y + eyeHeight;
            originYaw = yaw * Mathf.Rad2Deg;
            if (xrOrigin != null) xrOrigin.localScale = Vector3.one * worldScale;
            if (cam != null) cam.cullingMask &= ~(1 << Layers.PlayerHead);
            if (startInThirdPerson) { thirdPerson = true; thirdSnap = true; if (cam != null) cam.cullingMask |= 1 << Layers.PlayerHead; }
            TrySetDeviceOrigin();
        }

        /// <summary>Move the duck (capsule and body) to a point; y is a hint, the duck lands on the surface below it.</summary>
        public void Teleport(Vector3 pos, float yawRad)
        {
            mover.enabled = false; mover.transform.position = pos; mover.enabled = true;
            vel = Vector3.zero; vy = 0f; yaw = yawRad;
            body.Teleport(new Vector3(pos.x, WorldQueries.GroundNear(pos.x, pos.z, pos.y), pos.z), yawRad);
            eyeY = body.BaseY + eyeHeight; eyeYVel = 0f; thirdSnap = true;
        }

        /// <summary>Become another duck: swap places, headings and looks with the duck most in front of you (or the nearest).</summary>
        public void SwapWithNearest()
        {
            MicroduckVR.Flock.DuckBrain best = null; float bs = -1e9f;
            var f = cam != null ? cam.transform.forward : GltfSpace.Forward(yaw); f.y = 0f; f.Normalize();
            foreach (var b in MicroduckVR.Flock.DuckBrain.All)
            {
                var to = b.Pos - body.Pos; to.y = 0f; float d = to.magnitude; if (d < 1e-3f) continue;
                float score = Vector3.Dot(to / d, f) * 2f - d;          // in front and close
                if (score > bs) { bs = score; best = b; }
            }
            if (best == null) return;
            var otherSetup = best.GetComponent<DuckSetup>();
            Vector3 myPos = body.Pos, hisPos = best.Pos; float myYaw = yaw, hisYaw = best.Body.Yaw;
            bool skating = skates.On; if (skating) skates.Toggle(yaw, Vector3.zero);        // the skates' own colours stay out of the reskin
            (setup.skin, otherSetup.skin) = (otherSetup.skin, setup.skin);
            MicroduckVR.Comic.ComicLook.ApplyToDuck(body.Model.GetChild(0), setup.skin);
            MicroduckVR.Comic.ComicLook.ApplyToDuck(best.Body.Model.GetChild(0), otherSetup.skin);
            best.Teleport(myPos, myYaw);
            Teleport(hisPos + Vector3.up * 0.02f, hisYaw);
            originYaw += Mathf.DeltaAngle(myYaw * Mathf.Rad2Deg, hisYaw * Mathf.Rad2Deg);   // keep looking the way the new duck faces
            thirdSnap = true;
            var au = GetComponent<MicroduckVR.Audio.DuckAudio>(); if (au != null) au.Chirp();
            body.PlayEmote(EmoteKind.Nod);
            if (skating) skates.Toggle(yaw, Vector3.zero);
        }

        /// <summary>Switches between the first-person and the third-person view.</summary>
        public void SetThirdPerson(bool on)
        {
            thirdPerson = on; thirdSnap = true; ViewToggles++;
            if (cam != null) { if (on) cam.cullingMask |= 1 << Layers.PlayerHead; else cam.cullingMask &= ~(1 << Layers.PlayerHead); }
            if (vignette != null) vignette.Pulse(0.6f);
        }

        void OnDestroy() { input?.Disable(); if (Instance == this) Instance = null; }

        static void TrySetDeviceOrigin()
        {
            var subs = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
        }

        float HeadYaw => cam != null ? cam.transform.eulerAngles.y * Mathf.Deg2Rad : yaw;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (DebugHead.HasValue && cam != null) cam.transform.localRotation = DebugHead.Value;

            // ---- right stick: turns the view in both views (smooth or snap); the duck's head looks where you look
            Vector2 rs = input.Turn.ReadValue<Vector2>();
            float tx = DebugTurn ?? rs.x;
            if (thirdPerson && input.Recenter.WasPressedThisFrame() && cam != null)
            {
                // third person, right stick click: swing the view round behind the duck (a cut, not a glide)
                originYaw += Mathf.DeltaAngle(cam.transform.eulerAngles.y, yaw * Mathf.Rad2Deg);
                thirdSnap = true; if (vignette != null) vignette.Pulse(0.4f);
            }
            if (turnMode == TurnMode.Smooth)
            {
                float wantTurn = Mathf.Abs(tx) > 0.2f ? Mathf.Sign(tx) * Mathf.InverseLerp(0.2f, 1f, Mathf.Abs(tx)) * smoothTurnDegPerSec : 0f;
                turnVel = Mathf.MoveTowards(turnVel, wantTurn, smoothTurnDegPerSec * 4f * dt);   // eased start and stop
                float d = turnVel * dt;
                originYaw += d; yaw += d * Mathf.Deg2Rad;
            }
            else
            {
                if (!turnLatched && Mathf.Abs(tx) > 0.7f)
                {
                    turnLatched = true;
                    float d = Mathf.Sign(tx) * snapDegrees;
                    originYaw += d; yaw += d * Mathf.Deg2Rad; SnapCount++;
                    if (vignette != null) vignette.Pulse(0.35f);
                    thirdSnap = true;                                  // third person: jump to the new side, no orbiting glide
                }
                else if (Mathf.Abs(tx) < 0.3f) turnLatched = false;
            }

            // ---- walk, relative to where the player looks
            Vector2 stick = DebugMove ?? input.Move.ReadValue<Vector2>();
            if (stick.magnitude < 0.15f) stick = Vector2.zero;
            if (MicroduckVR.Games.RaceGame.Frozen) stick = Vector2.zero;                 // 3, 2, 1...
            // first person: you walk towards where you look. Third person: the duck goes by the view's heading, which only
            // the right stick turns, so turning your head to look round never turns or steers the duck.
            bool headSteers = !thirdPerson;
            float hy = headSteers ? HeadYaw : originYaw * Mathf.Deg2Rad;
            Vector3 fwd = GltfSpace.Forward(hy), right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 want = (fwd * stick.y + right * stick.x) * (Gait.MaxSpeed * speedScale);
            if (want.magnitude > Gait.MaxSpeed * speedScale) want = want.normalized * Gait.MaxSpeed * speedScale;
            if (DebugWalk.HasValue) want = DebugWalk.Value.normalized * Gait.MaxSpeed * speedScale;
            if (MicroduckVR.Games.RaceGame.Active) want *= 1.9f;                                 // race pace (skates are faster still)
            RawWant = want; if (WantFilter != null) want = WantFilter(this, want); FinalWant = want;
            var surf = SurfaceTag.At(mover.transform.position);
            SurfaceType surfType = surf != null ? surf.Kind : SurfaceType.Wood;
            float prevYaw = yaw;
            Vector3 before = mover.transform.position;
            if (skates.On)
            {
                // on skates: the stick says where to go (relative to the head); the skates carve towards it
                Vector3 stickW = fwd * stick.y + right * stick.x;
                if (stickW.magnitude > 1f) stickW.Normalize();
                if (DebugWalk.HasValue) stickW = DebugWalk.Value.normalized;
                vel = skates.Step(dt, stickW, surf != null ? surf.Friction : 0.7f, mover.transform.position, ref yaw);
            }
            else
            {
                if (surfType == SurfaceType.Water) want *= 0.55f;
                float grip = surf != null ? Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(0.15f, 0.7f, surf.Friction)) : 1f;   // tiles: you slide
                vel = Vector3.MoveTowards(vel, want, 0.9f * grip * dt);   // gentle acceleration (comfort)

                // ---- body facing: walk direction, or follow the head when it looks far away
                float targetYaw = yaw;
                if (vel.magnitude > 0.02f) targetYaw = Mathf.Atan2(vel.x, vel.z);
                else if (headSteers && Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, hy * Mathf.Rad2Deg)) > bodyFollowDeg) targetYaw = hy;
                float dy = Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, targetYaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                yaw += Mathf.Clamp(dy, -Gait.MaxYawRate * 1.4f * dt, Gait.MaxYawRate * 1.4f * dt);
            }
            yawRate = dt > 0f ? Mathf.DeltaAngle(prevYaw * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad / dt : 0f;

            // ---- move the capsule
            vy = mover.isGrounded ? -0.05f : vy - 9.81f * dt;
            Vector3 step = new Vector3(vel.x, vy, vel.z) * dt;
            mover.Move(step);
            if (skates.On) skates.AfterMove(step, mover.transform.position - before);
            Vector3 p = mover.transform.position;
            Vector3 realVel = new Vector3(vel.x, 0f, vel.z);
            Walked += realVel.magnitude * dt;
            Turned += Mathf.Abs(Mathf.DeltaAngle(lastYawDeg, yaw * Mathf.Rad2Deg)); lastYawDeg = yaw * Mathf.Rad2Deg;

            // ---- beak and grabbing
            float trig = BagMenu.Busy || MicroduckVR.Custom.WorldPanel.AnyAimed ? 0f : (DebugBeak ?? input.Beak.ReadValue<float>());   // the trigger works the bag while it is open
            bool open = trig > 0.35f;
            if (held == null)
            {
                body.JawTarget = trig * 0.6f;
                var near = Grabbable.Nearest(body.BeakGap(), 0.26f);                  // the head is well above the floor: look far enough down
                bool reach = open && near != null && near.Centre.y < p.y + 0.1f;
                body.ReachState.target = reach ? near.Centre : (Vector3?)null;
                body.ReachState.weight = reach ? 1f : 0f;
                regrabWait -= dt;
                if (beakWasOpen && !open && regrabWait <= 0f)        // not straight after a drop: a quick squeeze must not bite the same thing again
                {
                    var g = Grabbable.Nearest(body.BeakGap(), 0.03f);          // measured to the thing's surface, so big and off-centre things work too
                    if (g != null && g.TryHold(this)) { held = g; GrabCount++; body.JawStop = 0.12f; }
                }
            }
            else
            {
                body.ReachState.weight = 0f; body.ReachState.target = null;
                body.JawTarget = 0f;
                if (open && !beakWasOpen) { held.Release(realVel); held = null; DropCount++; regrabWait = 0.6f; body.JawStop = 0f; body.JawTarget = 0.5f; }
            }
            beakWasOpen = open;

            if (!BagMenu.Busy && FaceButtonsClaimed == 0 && (input.Chirp.WasPressedThisFrame() || DebugChirp)) { DebugChirp = false; chirpT = 0.25f; ChirpCount++; var au = GetComponent<MicroduckVR.Audio.DuckAudio>(); if (au != null) au.Chirp(); }
            if (chirpT > 0f) { chirpT -= dt; if (held == null) body.JawTarget = Mathf.Max(body.JawTarget, 0.55f); }
            if (input.Emote.WasPressedThisFrame() && !MicroduckVR.Custom.MirrorStation.InZone) body.PlayEmote(EmoteKind.Dance);      // at the mirror X opens the board
            if (!BagMenu.Busy && FaceButtonsClaimed == 0 && input.Skates.WasPressedThisFrame() && !MicroduckVR.Games.RoundupGame.Active) skates.Toggle(yaw, vel);
            if (skates.On && MicroduckVR.Games.RoundupGame.Active) skates.Toggle(yaw, vel);                 // no skates in a roundup
            if (input.View.WasPressedThisFrame()) SetThirdPerson(!thirdPerson);

            // ---- gaze from the head
            // first person: the duck looks where you look; third person: it looks the way it faces, not where your head turns
            if (cam != null) body.LookAt.gazeDir = headSteers ? cam.transform.forward : (Vector3?)null;

            // bed: boing boing (the body hops; the camera only follows a damped fraction of it)
            bedT = surfType == SurfaceType.Bed ? bedT + dt : 0f;
            body.Hop = surfType == SurfaceType.Bed ? Mathf.Abs(Mathf.Sin(bedT * 6.5f)) * 0.028f : Mathf.MoveTowards(body.Hop, 0f, 0.2f * dt);
            body.Step(dt, new Vector3(p.x, p.y, p.z), yaw, realVel, yawRate);

            if (held != null)
            {
                // held by its middle, just in front of the beak (not by its pivot, which may be at its foot)
                var hr = Quaternion.LookRotation(body.HeadDir(), Vector3.up);
                held.transform.rotation = hr;
                held.transform.position = body.BeakGap() + body.HeadDir() * Mathf.Min(held.Radius * 0.6f, 0.02f) - hr * Vector3.Scale(held.CentreLocal, held.transform.lossyScale);
            }

            // comic speed lines when skating fast (web: from 0.22 m/s, 2.5 per m/s, at most 0.8; full while boosting),
            // with the web's threshold scaled to the VR skates' lower top speed
            if (vignette != null)
                vignette.SpeedLines = skates.On ? Mathf.Max(Mathf.Clamp((realVel.magnitude - 0.18f * skates.comfortScale) * 2.5f, 0f, 0.8f), skates.Boosting ? 1f : 0f) : 0f;
            if (vignette != null)
                vignette.Target =vignetteStrength * Mathf.Clamp01(realVel.magnitude / (skates.On ? skates.TopSpeed : Gait.MaxSpeed) * (skates.On ? 0.9f : 0.8f) + (skates.Drifting ? 0.25f : 0f) + (skates.On ? 0f : Mathf.Abs(yawRate) * 0.25f) + Mathf.Abs(turnVel) / smoothTurnDegPerSec * 0.6f);
        }

        void LateUpdate()
        {
            if (xrOrigin == null || cam == null) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            if (DebugHead.HasValue) cam.transform.localRotation = DebugHead.Value;
            xrOrigin.localScale = Vector3.one * worldScale;
            xrOrigin.rotation = Quaternion.Euler(0f, originYaw, 0f);

            // eye height follows the ground point with a damped spring: no bob, no bow, no fall tumble
            float target = mover.transform.position.y + eyeHeight + body.Hop * 0.3f + body.SkateW * SkatePair.Height;
            float k = 60f, c = 2f * Mathf.Sqrt(k);
            eyeYVel += (k * (target - eyeY) - c * eyeYVel) * dt;
            eyeY += eyeYVel * dt;
            if (Mathf.Abs(target - eyeY) > 0.3f) { eyeY = target; eyeYVel = 0f; }

            Vector3 eye = new Vector3(mover.transform.position.x, eyeY, mover.transform.position.z);
            if (thirdPerson)
            {
                // behind and above the duck, in the view's own heading (only the right stick turns it), smoothly following
                // at the mirror the camera comes in over the shoulder, so the board and the reflection are both in view
                mirrorBlend = Mathf.MoveTowards(mirrorBlend, MicroduckVR.Custom.MirrorStation.InZone ? 1f : 0f, 2f * dt);
                float mb = mirrorBlend * mirrorBlend * (3f - 2f * mirrorBlend);
                Vector3 back = Quaternion.Euler(0f, originYaw, 0f) * new Vector3(0f, Mathf.Lerp(thirdUp, 0.13f, mb), -Mathf.Lerp(thirdBack, 0.22f, mb));
                Vector3 want = eye + back;
                // never inside a wall or a piece of furniture: first try rising over it (looking down a little more,
                // like most third-person cameras), and only pull in towards the duck's head if that is blocked too
                Vector3 head = eye + Vector3.up * 0.02f, d = want - head;
                if (Physics.SphereCast(head, 0.03f, d.normalized, out var hit, d.magnitude, WorldQueries.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    Vector3 high = eye + Quaternion.Euler(0f, originYaw, 0f) * new Vector3(0f, thirdUp + 0.13f, -thirdBack * 0.8f), dh = high - head;
                    if (!Physics.SphereCast(head, 0.03f, dh.normalized, out var hit2, dh.magnitude, WorldQueries.WorldMask, QueryTriggerInteraction.Ignore)) want = high;
                    else want = head + d.normalized * Mathf.Max(0.06f, Mathf.Max(hit.distance, hit2.distance * d.magnitude / dh.magnitude) - 0.01f);
                }
                if (thirdSnap) { thirdPos = want; thirdVel = Vector3.zero; thirdSnap = false; }
                else thirdPos = Vector3.SmoothDamp(thirdPos, want, ref thirdVel, thirdLag, Mathf.Infinity, dt);
                eye = thirdPos;
            }
            // Only a slowly drifting baseline of the head position goes into the origin. The tracked pose
            // itself (applied by the TrackedPoseDriver right before rendering) stays untouched on top of it,
            // so head motion is never a frame late: no judder when turning the head.
            Vector3 headLocal = cam.transform.localPosition;
            headBaseline = Vector3.Lerp(headBaseline, headLocal, 1f - Mathf.Exp(-dt / 1.5f));
            xrOrigin.position = eye - xrOrigin.rotation * (headBaseline * worldScale);
        }
    }
}
