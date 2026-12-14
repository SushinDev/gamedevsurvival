using System;
using UnityEngine;

namespace StarterAssets
{
    /// <summary>
    /// How a critter gets around. CritterBrain decides where to go and asks its mover to take it there, so the same brain
    /// can drive a rat walking a NavMesh or, later, a roach crawling on walls. A mover also handles being picked up,
    /// thrown and landing again.
    /// </summary>
    public abstract class CritterMover : MonoBehaviour
    {
        /// <summary>Fires when the critter has ended up somewhere it can never get back from. The brain kills it.</summary>
        public event Action OnStranded;

        protected void RaiseStranded() => OnStranded?.Invoke();

        /// <summary>On its feet and able to follow orders. False while held, flying through the air or tumbling.</summary>
        public abstract bool CanAct { get; }

        /// <summary>In the middle of something it has to finish first, like a jump. The brain waits.</summary>
        public abstract bool IsBusy { get; }

        /// <summary>Has reached the point it was last sent to, or has nowhere to go.</summary>
        public abstract bool HasArrived { get; }

        /// <summary>Heads for point at speed (meters per second).</summary>
        public abstract void MoveTo(Vector3 point, float speed);

        /// <summary>Stands still.</summary>
        public abstract void Stop();

        /// <summary>Turns on the spot to face point.</summary>
        public abstract void FaceTowards(Vector3 point);

        /// <summary>The nearest point to near (within searchRadius) the critter could stand on.</summary>
        public abstract bool TryGetStandPoint(Vector3 near, float searchRadius, out Vector3 point);

        /// <summary>True if the critter can get to point, and how far it would have to go.</summary>
        public abstract bool CanReach(Vector3 point, out float pathLength);

        /// <summary>
        /// A random reachable spot within radius. With nearWall it prefers spots along walls, like a real rat.
        /// A heightChange other than 0 looks for a spot about that far above (positive) or below (negative), like up on a
        /// counter or down on the floor, instead of one on the same level.
        /// </summary>
        public abstract bool TryGetWanderPoint(float radius, bool nearWall, float heightChange, out Vector3 point);

        /// <summary>
        /// Leaves the ground and flies off at velocity, like a leap. It lands and carries on by itself, the same as after
        /// being thrown. False if it can't right now (held, already in the air, mid-jump), or this mover can't leap.
        /// </summary>
        public virtual bool Launch(Vector3 velocity) => false;

        /// <summary>
        /// A spot about distance along the way to target, following the route around walls where the mover knows it.
        /// pathLength is the whole way to target. False if target can't be reached.
        /// </summary>
        public virtual bool TryGetPointToward(Vector3 target, float distance, out Vector3 point, out float pathLength)
        {
            point = default;
            if (!TryGetStandPoint(target, 0.5f, out Vector3 end) || !CanReach(end, out pathLength)) { pathLength = 0.0f; return false; }

            Vector3 step = Vector3.MoveTowards(transform.position, end, distance);
            return TryGetStandPoint(step, 1.0f, out point);
        }
    }
}
