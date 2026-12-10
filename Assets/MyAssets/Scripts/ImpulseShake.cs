using Unity.Cinemachine;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// Shared camera shake, sent through a Cinemachine Impulse Source (the player camera's Impulse Listener feels it).
    /// Used by the poop shake (a fading vibration) and the pistol (a single kick).
    /// </summary>
    public static class ImpulseShake
    {
        /// <summary>
        /// Sets the source up with this shape and length (only when they've changed), then sends the shake.
        /// shapeKey is any number that changes whenever the shape should be rebuilt, e.g. the settings it's made from.
        /// </summary>
        public static void Send(CinemachineImpulseSource source, System.Func<AnimationCurve> makeShape, float duration,
                                ref float builtKey, float shapeKey, Vector3 velocity)
        {
            if (source == null) return;

            CinemachineImpulseDefinition definition = source.ImpulseDefinition;
            if (definition.ImpulseShape != CinemachineImpulseDefinition.ImpulseShapes.Custom || builtKey != shapeKey)
            {
                definition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Custom;
                definition.CustomImpulseShape = makeShape();
                definition.ImpulseDuration = duration;
                definition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
                builtKey = shapeKey;
            }

            source.GenerateImpulseWithVelocity(velocity);
        }

        /// <summary>+1, -1, +1... over 0 to 1, shrinking to 0 by the end. A rumble.</summary>
        public static AnimationCurve Vibration(float cycles)
        {
            int peaks = Mathf.Max(2, Mathf.RoundToInt(cycles * 2.0f));
            var keys = new Keyframe[peaks + 2];
            keys[0] = new Keyframe(0.0f, 0.0f);

            for (int i = 1; i <= peaks; i++)
            {
                float time = (i - 0.5f) / peaks;
                float fade = 1.0f - time;
                keys[i] = new Keyframe(time, (i % 2 == 1 ? 1.0f : -1.0f) * fade * fade);
            }

            keys[peaks + 1] = new Keyframe(1.0f, 0.0f);
            return new AnimationCurve(keys);
        }

        /// <summary>One sharp push that eases back. snap is how much of the time (0 to 1) the push itself takes.</summary>
        public static AnimationCurve Kick(float snap)
        {
            snap = Mathf.Clamp(snap, 0.01f, 0.9f);
            return new AnimationCurve(
                new Keyframe(0.0f, 0.0f, 0.0f, 0.0f),
                new Keyframe(snap, 1.0f, 0.0f, 0.0f),
                new Keyframe(1.0f, 0.0f, 0.0f, 0.0f));
        }
    }
}
