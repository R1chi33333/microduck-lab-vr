using UnityEngine;

namespace MicroduckVR.World
{
    /// <summary>
    /// Makes a plush toy or cushion feel soft. When a duck walks into it, stands on it, or it hits something or lands,
    /// its look squashes along that direction (fatter the other way, so it keeps its volume) and then springs back with a
    /// small wobble. Only the look changes: the collider and the physics stay as they are, so this never changes where
    /// anything can walk, and each PC runs it on its own (nothing to sync in co-op).
    /// </summary>
    [DisallowMultipleComponent]
    public class Squishy : MonoBehaviour
    {
        /// <summary>How far it can squash (0.3 = to 70% of its size along the push).</summary>
        [Range(0.05f, 0.5f)] public float maxSquash = 0.3f;
        /// <summary>Spring stiffness: higher springs back faster.</summary>
        public float stiffness = 170f;
        /// <summary>Spring damping: lower wobbles longer.</summary>
        public float damping = 9f;
        /// <summary>Squash per m/s of impact.</summary>
        public float impactSquash = 0.12f;
        /// <summary>How far (m) the top gives under a duck standing on it.</summary>
        public float standSink = 0.012f;

        Transform pivot, inner;
        float height = 0.2f;                // how tall the look is, for turning a sink in metres into a squash
        float amount, speed, held;          // squash now, its rate, and a squash held by a duck pressing in this frame
        Vector3 dir = Vector3.up;           // world direction of the squash
        bool built;

        void Awake() { Build(); }

        /// <summary>
        /// Puts the toy's parts under root → pivot (at the bottom middle) → inner, so the pivot can be turned towards the
        /// push and scaled while inner turns back: the parts get squashed along one world direction, whatever it is.
        /// </summary>
        void Build()
        {
            if (built) return;
            built = true;
            var rends = GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;
            var b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            height = Mathf.Max(b.size.y, 0.01f);
            var bottom = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));

            pivot = new GameObject("squish").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = bottom;
            inner = new GameObject("parts").transform;
            inner.SetParent(pivot, false);
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c == pivot) continue;
                c.SetParent(inner, true);
            }
        }

        /// <summary>A duck is pressing into it this frame from direction d (world, towards the toy), at walking speed v.</summary>
        public void Press(Vector3 d, float v)
        {
            if (d.sqrMagnitude < 1e-6f) return;
            float want = Mathf.Clamp(0.08f + v * 0.35f, 0f, maxSquash * 0.8f);
            if (want >= held) { held = want; SetDir(d); }
        }

        /// <summary>A duck is standing on it this frame: the top gives a little under it.</summary>
        public void Stand()
        {
            float want = Mathf.Min(standSink / height, maxSquash);
            if (want >= held) { held = want; SetDir(Vector3.down); }
        }

        /// <summary>A knock from direction d (world) at speed v (m/s): squashes, then it springs back.</summary>
        public void Hit(Vector3 d, float v)
        {
            if (d.sqrMagnitude < 1e-6f || v < 0.15f) return;
            SetDir(d);
            speed += Mathf.Min(v * impactSquash, maxSquash) * stiffness * 0.12f;
        }

        void SetDir(Vector3 d)
        {
            d.Normalize();
            // keep the old direction while it is still squashed a lot, so it doesn't snap round mid-wobble
            if (Mathf.Abs(amount) < 0.05f || Vector3.Dot(d, dir) < 0f) dir = d; else dir = Vector3.Slerp(dir, d, 0.3f).normalized;
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return;
            // the contact normal points from the other thing into this one: that's the way it gets squashed
            Hit(-c.GetContact(0).normal, c.relativeVelocity.magnitude);
        }

        void Update()
        {
            if (pivot == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            // spring towards the held squash (a duck leaning on it), or towards 0 once nobody presses
            float acc = -stiffness * (amount - held) - damping * speed;
            speed += acc * dt;
            amount = Mathf.Clamp(amount + speed * dt, -maxSquash * 0.5f, maxSquash);
            held = Mathf.MoveTowards(held, 0f, dt * 3f);   // a press lasts only while the duck keeps leaning in

            if (Mathf.Abs(amount) < 1e-4f && Mathf.Abs(speed) < 1e-3f)
            {
                amount = 0f; speed = 0f;
                if (pivot.localScale != Vector3.one) { pivot.localRotation = Quaternion.identity; pivot.localScale = Vector3.one; inner.localRotation = Quaternion.identity; }
                return;
            }
            // squash along dir, bulge sideways to keep the volume: scale (1-a) along, 1/sqrt(1-a) across
            float along = 1f - amount, across = 1f / Mathf.Sqrt(Mathf.Max(along, 0.2f));
            var localDir = transform.InverseTransformDirection(dir);
            var turn = Quaternion.FromToRotation(Vector3.up, localDir);
            pivot.localRotation = turn;
            pivot.localScale = new Vector3(across, along, across);
            inner.localRotation = Quaternion.Inverse(turn);
        }
    }
}
