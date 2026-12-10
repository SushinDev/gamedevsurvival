using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Makes chains of bones (a tail, legs, a head) floppy: they swing, lag behind and droop under gravity, and rest on
    /// whatever they touch, on top of whatever the Animator is playing. No extra physics bodies, so the item stays one
    /// Rigidbody and picking up, throwing, saving and so on are untouched.
    /// Each chain can be floppy always, only while the item is held, or never. Put it on the root of the prefab (next to
    /// the Item) and list the bones of each chain from the body outwards.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class FloppyLimbs : MonoBehaviour
    {
        public enum When { Always, WhileHeld, Never }

        [Serializable]
        public class Chain
        {
            [Tooltip("Just a label, like Tail")]
            public string Name = "Chain";
            [Tooltip("The bones from the body outwards, like Tail1, Tail2, Tail3, Tail4. The first one swings from where it is")]
            public Transform[] Bones = new Transform[0];
            [Tooltip("Optional. A point past the last bone (like the top of the head) that the last bone points at. " +
                     "Left empty, the last bone carries on as long as the bone before it")]
            public Transform Tip;
            [Tooltip("When it's floppy. Otherwise it just plays the animation")]
            public When Floppy = When.Always;

            [Tooltip("How strongly it springs back to the animated pose. 0 is completely limp, 1 is stiff")]
            [Range(0.0f, 1.0f)] public float Stiffness = 0.05f;
            [Tooltip("Stiffness while the item is held, so it can hang limp from the hand. Usually lower than Stiffness")]
            [Range(0.0f, 1.0f)] public float HeldStiffness = 0.02f;
            [Tooltip("How quickly its swinging dies down. 0 swings forever, 1 doesn't swing at all")]
            [Range(0.0f, 1.0f)] public float Damping = 0.15f;
            [Tooltip("How much gravity pulls on it. 1 is normal, 0 none")]
            public float Gravity = 1.0f;
            [Tooltip("The most each joint can bend away from its animated pose, in degrees, so legs don't fold through the body")]
            [Range(0.0f, 180.0f)] public float MaxBend = 60.0f;
            [Tooltip("How thick it is for bumping into things, in meters. 0 to pass through everything")]
            [Min(0.0f)] public float Radius = 0.012f;

            // per point along the chain: the end of each bone
            [NonSerialized] public Vector3[] Position, Previous, Animated;
            [NonSerialized] public Quaternion[] RestRotation;
            [NonSerialized] public Vector3 TipLocal;
            [NonSerialized] public Vector3 LastAnchor, LastAnimatedEnd;
            [NonSerialized] public float AwakeUntil;
            [NonSerialized] public float Weight;
            [NonSerialized] public bool NeedsReset = true;
            [NonSerialized] public bool Valid;
        }

        public Chain[] Chains = new Chain[0];

        [Tooltip("Seconds to ease into or out of being floppy, for chains that are only floppy while held")]
        [Min(0.01f)] public float BlendTime = 0.15f;
        [Tooltip("What the chains bump into")]
        public LayerMask CollideWith = ~0;
        [Tooltip("Stops working things out once nothing has moved for this long, until something does. Saves time with " +
                 "lots of bodies lying around")]
        [Min(0.0f)] public float SleepAfter = 1.0f;

        private Item _item;
        private float _stillFor;
        private Vector3 _lastRootPosition;
        private Quaternion _lastRootRotation;

        private static readonly Collider[] _overlaps = new Collider[16];
        private static SphereCollider _probe;

        private void Awake()
        {
            _item = GetComponent<Item>();

            foreach (Chain chain in Chains)
            {
                chain.Valid = chain.Bones != null && chain.Bones.Length > 0 && Array.TrueForAll(chain.Bones, b => b != null);
                if (!chain.Valid) continue;

                int count = chain.Bones.Length;
                chain.Position = new Vector3[count];
                chain.Previous = new Vector3[count];
                chain.Animated = new Vector3[count];
                chain.RestRotation = new Quaternion[count];
                for (int i = 0; i < count; i++) chain.RestRotation[i] = chain.Bones[i].localRotation;

                // the last bone's end, in its own space
                Transform last = chain.Bones[count - 1];
                if (chain.Tip != null) chain.TipLocal = last.InverseTransformPoint(chain.Tip.position);
                else if (count > 1) chain.TipLocal = Vector3.up * last.InverseTransformVector(last.position - chain.Bones[count - 2].position).magnitude;
                else chain.TipLocal = Vector3.up * last.InverseTransformVector(Vector3.up * 0.05f).magnitude;
            }
        }

        private void OnEnable()
        {
            foreach (Chain chain in Chains) chain.NeedsReset = true;
            _stillFor = 0.0f;
        }

        // the bones go back to their resting pose before the Animator runs, so if it isn't playing anything (or is culled)
        // last frame's flop isn't added onto again
        private void Update()
        {
            foreach (Chain chain in Chains)
            {
                if (!chain.Valid || chain.Weight <= 0.0f) continue;
                for (int i = 0; i < chain.Bones.Length; i++) chain.Bones[i].localRotation = chain.RestRotation[i];
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool held = _item != null && _item.IsHeld;

            // asleep: lying still, so the last flop is just put back on
            bool moved = (transform.position - _lastRootPosition).sqrMagnitude > 1e-8f || Quaternion.Angle(transform.rotation, _lastRootRotation) > 0.01f;
            _lastRootPosition = transform.position;
            _lastRootRotation = transform.rotation;
            if (moved || held) _stillFor = 0.0f;
            else _stillFor += dt;
            bool asleep = SleepAfter > 0.0f && _stillFor > SleepAfter;

            foreach (Chain chain in Chains)
            {
                if (!chain.Valid) continue;

                bool active = chain.Floppy == When.Always || (chain.Floppy == When.WhileHeld && held);
                if (dt > 0.0f) chain.Weight = Mathf.MoveTowards(chain.Weight, active ? 1.0f : 0.0f, dt / BlendTime);
                if (chain.Weight <= 0.0f)
                {
                    chain.NeedsReset = true;
                    continue;
                }

                ReadAnimated(chain);

                // the animation moving it (a living rat sniffing about) wakes it as well
                Vector3 animatedEnd = chain.Animated[chain.Animated.Length - 1];
                if ((animatedEnd - chain.LastAnimatedEnd).sqrMagnitude > 1e-8f) chain.AwakeUntil = Time.time + SleepAfter;
                chain.LastAnimatedEnd = animatedEnd;

                if (dt > 0.0f && (!asleep || Time.time < chain.AwakeUntil || chain.NeedsReset)) Simulate(chain, dt, held ? chain.HeldStiffness : chain.Stiffness);
                Apply(chain);
            }
        }

        // where the end of each bone is in the animated pose
        private static void ReadAnimated(Chain chain)
        {
            int count = chain.Bones.Length;
            for (int i = 0; i < count - 1; i++) chain.Animated[i] = chain.Bones[i + 1].position;
            chain.Animated[count - 1] = chain.Bones[count - 1].TransformPoint(chain.TipLocal);
        }

        private void Simulate(Chain chain, float dt, float stiffness)
        {
            int count = chain.Bones.Length;
            Vector3 anchor = chain.Bones[0].position;

            // first time, or teleported (loaded, swapped, snapped into a hand): start from the animated pose
            if (chain.NeedsReset || (anchor - chain.LastAnchor).sqrMagnitude > 0.25f)
            {
                for (int i = 0; i < count; i++) chain.Position[i] = chain.Previous[i] = chain.Animated[i];
                chain.NeedsReset = false;
            }
            chain.LastAnchor = anchor;

            float keep = Mathf.Pow(1.0f - chain.Damping, dt * 60.0f);
            float spring = 1.0f - Mathf.Pow(1.0f - stiffness, dt * 60.0f);
            Vector3 fall = Physics.gravity * (chain.Gravity * dt * dt);

            // swing on, fall, and spring back toward the animation
            for (int i = 0; i < count; i++)
            {
                Vector3 velocity = (chain.Position[i] - chain.Previous[i]) * keep;
                chain.Previous[i] = chain.Position[i];
                chain.Position[i] += velocity + fall;
                chain.Position[i] += (chain.Animated[i] - chain.Position[i]) * spring;
            }

            // then each bone, from the body out: no more bent than allowed, the right length, and not inside anything
            Quaternion bent = Quaternion.identity;
            Vector3 parent = anchor, animatedParent = anchor;
            float maxBend = chain.MaxBend * Mathf.Deg2Rad;

            for (int i = 0; i < count; i++)
            {
                Vector3 animatedDirection = chain.Animated[i] - animatedParent;
                float length = animatedDirection.magnitude;
                if (length < 1e-5f)
                {
                    chain.Position[i] = parent;
                    animatedParent = chain.Animated[i];
                    continue;
                }

                Vector3 expected = bent * (animatedDirection / length);
                Vector3 direction = chain.Position[i] - parent;
                direction = direction.sqrMagnitude > 1e-10f ? Vector3.RotateTowards(expected, direction.normalized, maxBend, 0.0f) : expected;
                chain.Position[i] = parent + direction * length;

                if (chain.Radius > 0.0f && PushOut(ref chain.Position[i], chain.Radius))
                {
                    Vector3 pushed = chain.Position[i] - parent;
                    if (pushed.sqrMagnitude > 1e-10f) chain.Position[i] = parent + pushed.normalized * length;
                }

                Vector3 final = (chain.Position[i] - parent) / length;
                bent = Quaternion.FromToRotation(bent * (animatedDirection / length), final) * bent;
                parent = chain.Position[i];
                animatedParent = chain.Animated[i];
            }
        }

        // turns each bone to point at its simulated end, blended by how floppy the chain is right now
        private static void Apply(Chain chain)
        {
            int count = chain.Bones.Length;
            for (int i = 0; i < count; i++)
            {
                Transform bone = chain.Bones[i];
                Vector3 end = i < count - 1 ? chain.Bones[i + 1].position : bone.TransformPoint(chain.TipLocal);
                Vector3 from = end - bone.position;
                Vector3 to = chain.Position[i] - bone.position;
                if (from.sqrMagnitude < 1e-10f || to.sqrMagnitude < 1e-10f) continue;

                Quaternion turn = Quaternion.FromToRotation(from, to);
                bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, chain.Weight) * bone.rotation;
            }
        }

        // nudges a point out of anything solid it's inside, other than this item and the player
        private bool PushOut(ref Vector3 point, float radius)
        {
            SphereCollider probe = Probe();
            probe.radius = radius;

            int count = Physics.OverlapSphereNonAlloc(point, radius, _overlaps, CollideWith, QueryTriggerInteraction.Ignore);
            bool pushed = false;

            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                if (other == probe || other is CharacterController || other.transform.IsChildOf(transform)) continue;

                if (Physics.ComputePenetration(probe, point, Quaternion.identity, other, other.transform.position, other.transform.rotation,
                                               out Vector3 direction, out float distance))
                {
                    point += direction * distance;
                    pushed = true;
                }
            }

            return pushed;
        }

        // one sphere shared by every floppy thing, only used to measure overlaps, parked far away where it touches nothing
        private static SphereCollider Probe()
        {
            if (_probe != null) return _probe;

            GameObject made = new GameObject("Floppy Limbs Probe") { hideFlags = HideFlags.HideAndDontSave };
            made.layer = 2; // Ignore Raycast
            made.transform.position = new Vector3(0.0f, -10000.0f, 0.0f);
            _probe = made.AddComponent<SphereCollider>();
            _probe.isTrigger = true;
            return _probe;
        }
    }
}
