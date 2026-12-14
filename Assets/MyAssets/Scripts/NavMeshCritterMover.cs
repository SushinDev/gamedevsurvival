using UnityEngine;
using UnityEngine.AI;

namespace StarterAssets
{
    /// <summary>
    /// Walks a critter around the NavMesh: up stairs, around corners, and across NavMesh Links with a little jump.
    /// The NavMeshAgent plans the path and this moves the Rigidbody along it, so the critter still pushes things.
    /// Picking it up hands it over to physics. Once it lands and settles it hops back onto the NavMesh. If it lands
    /// somewhere it can't walk back to where it started from (no NavMesh there, or a cut off bit like the top of a
    /// wall), it is stranded and the brain kills it.
    /// The NavMeshAgent's Agent Type, Radius, Height and Base Offset should match the critter.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Item))]
    public class NavMeshCritterMover : CritterMover
    {
        [Header("Walking")]
        [Tooltip("Degrees per second the critter can turn. 0 turns instantly")]
        [Min(0.0f)] public float TurnSpeed = 0.0f;

        // steps shorter than this (meters per physics step) don't change which way it faces
        private const float MinStep = 0.002f;

        // interpolation is switched off while it walks and put back when it goes back to physics (see Attach)
        private RigidbodyInterpolation _interpolation;
        private bool _interpolationOff;
        [Tooltip("How quickly it gets up to speed and stops")]
        public float Acceleration = 12.0f;
        [Tooltip("Off for something on wheels, like a roomba: it never takes the NavMesh Links (the Jump area) up onto or down off things")]
        public bool CanJump = true;

        [Header("Jumping")]
        [Tooltip("Meters per second across the ground while jumping a NavMesh Link")]
        public float JumpSpeed = 3.0f;
        [Tooltip("How far above the higher end of a jump the arc peaks")]
        public float JumpArc = 0.25f;
        [Tooltip("Seconds spent crouching before a jump")]
        public float CrouchTime = 0.15f;
        [Tooltip("Optional. The critter's model. Squashed while crouching and when landing")]
        public Transform Body;
        [Tooltip("How much the body squashes. 0.2 is 20% flatter")]
        [Range(0.0f, 0.6f)] public float Squash = 0.2f;

        [Header("Landing")]
        [Tooltip("Seconds after being let go before it tries to get back on its feet")]
        public float RecoverTime = 0.5f;
        [Tooltip("It has to be moving slower than this (meters per second) to count as settled")]
        public float SettleSpeed = 0.3f;
        [Tooltip("How far from the NavMesh it can be and still get back on")]
        public float SnapDistance = 0.4f;
        [Tooltip("Seconds settled with no NavMesh nearby before it counts as stranded")]
        public float StrandedTime = 1.5f;
        [Tooltip("Falling below this height strands it straight away")]
        public float KillHeight = -20.0f;
        [Tooltip("Never stranded: set down on any NavMesh, even one cut off from where it started, it carries on from there. For things the player moves around on purpose, like a roomba")]
        public bool NeverStranded = false;

        private enum Mode { Physics, Walking, Jumping }
        private Mode _mode = Mode.Physics;

        private NavMeshAgent _agent;
        private Rigidbody _body;
        private Item _item;
        private NavMeshQueryFilter _filter;
        private NavMeshPath _path;

        private float _physicsTime;
        private float _settledTime;
        private bool _warnedNoNavMesh;

        private Vector3 _facePoint;
        private float _faceUntil;

        // where it first stood on the NavMesh. landing somewhere it can't walk back here from strands it
        private Vector3 _home;
        private bool _hasHome;

        private Vector3 _jumpStart;
        private Vector3 _jumpEnd;
        private float _jumpTime;
        private float _jumpDuration;
        private float _jumpPeak;
        private float _landTime = -1.0f;
        private Vector3 _bodyScale = Vector3.one;

        public override bool CanAct => _mode == Mode.Walking && _agent.enabled && _agent.isOnNavMesh;
        public override bool IsBusy => _mode == Mode.Jumping;

        public override bool HasArrived
        {
            get
            {
                if (!CanAct) return false;
                if (_agent.pathPending) return false;
                if (!_agent.hasPath) return true;
                return !_agent.isOnOffMeshLink && _agent.remainingDistance <= _agent.stoppingDistance + 0.05f;
            }
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _body = GetComponent<Rigidbody>();
            _item = GetComponent<Item>();
            _path = new NavMeshPath();

            // the agent only plans. this script moves the body, so it can push things and be picked up
            _agent.updatePosition = false;
            _agent.updateRotation = false;
            _agent.autoTraverseOffMeshLink = false;
            _agent.acceleration = Acceleration;
            _agent.enabled = false;

            int areas = NavMesh.AllAreas;
            int jump = NavMesh.GetAreaFromName("Jump");
            if (!CanJump && jump >= 0) areas &= ~(1 << jump);
            _agent.areaMask = areas;
            _filter = new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = areas };

            // stay upright. it can still turn around its Y axis
            _body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            if (Body != null) _bodyScale = Body.localScale;
        }

        private void OnEnable() { _item = GetComponent<Item>(); _item.OnGrabbed += HandleGrabbed; }
        private void OnDisable() { if (_item != null) _item.OnGrabbed -= HandleGrabbed; }

        private void Start()
        {
            // placed in the level standing on the NavMesh: start walking straight away
            if (!_item.IsHeld && TryFindNavMesh(out Vector3 point)) Attach(point);
        }

        private void HandleGrabbed() => Detach();

        // ---------- modes ----------

        private void Attach(Vector3 pointOnMesh)
        {
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.isKinematic = true;

            // a kinematic body with interpolation drops the turns given to it with MoveRotation, so the critter kept
            // facing the wrong way. it moves every physics step while walking, so it doesn't need interpolation
            if (!_interpolationOff)
            {
                _interpolation = _body.interpolation;
                _body.interpolation = RigidbodyInterpolation.None;
                _interpolationOff = true;
            }

            _agent.enabled = true;
            _agent.Warp(pointOnMesh);

            transform.SetPositionAndRotation(pointOnMesh + Vector3.up * _agent.baseOffset, Quaternion.Euler(0.0f, transform.eulerAngles.y, 0.0f));
            _mode = Mode.Walking;
            _landTime = Time.time;

            if (!_hasHome || NeverStranded)
            {
                _home = pointOnMesh;
                _hasHome = true;
            }
        }

        private bool PathExists(Vector3 from, Vector3 to)
        {
            return NavMesh.CalculatePath(from, to, _filter, _path) && _path.status == NavMeshPathStatus.PathComplete;
        }

        private void Detach()
        {
            if (_agent.enabled) _agent.enabled = false;

            // drop any walking step still waiting to be applied, so it can't pull the body back where it was
            _body.position = transform.position;
            _body.rotation = transform.rotation;

            // back to the interpolation it had, so it flies smoothly when thrown
            if (_interpolationOff)
            {
                _body.interpolation = _interpolation;
                _interpolationOff = false;
            }

            _mode = Mode.Physics;
            _physicsTime = 0.0f;
            _settledTime = 0.0f;
            SetSquash(0.0f);
        }

        private void FixedUpdate()
        {
            if (_item.IsHeld)
            {
                if (_mode != Mode.Physics) Detach();
                _physicsTime = 0.0f;
                return;
            }

            float dt = Time.fixedDeltaTime;

            switch (_mode)
            {
                case Mode.Walking: Walk(dt); break;
                case Mode.Jumping: Jump(dt); break;
                case Mode.Physics: Land(dt); break;
            }
        }

        private void Walk(float dt)
        {
            if (!_agent.isOnNavMesh)
            {
                // the NavMesh moved or vanished under it. let physics take over and see where it ends up
                _body.isKinematic = false;
                Detach();
                return;
            }

            if (_agent.isOnOffMeshLink)
            {
                StartJump();
                return;
            }

            // nextPosition already includes the agent's base offset
            Vector3 step = _agent.nextPosition - _body.position;
            _body.MovePosition(_agent.nextPosition);

            // face the way the body actually moved this step. the agent's velocity and desiredVelocity can point
            // somewhere else (into a wall it is sliding along, or round a corner it hasn't reached), which looked like
            // walking sideways. tiny steps are ignored so it doesn't spin on the spot while stopping
            step.y = 0.0f;
            if (Time.time < _faceUntil) TurnTowards(_facePoint - transform.position, dt);
            else if (step.sqrMagnitude > MinStep * MinStep) TurnTowards(step, dt);

            // a quick squash when landing from a jump
            float sinceLanding = Time.time - _landTime;
            SetSquash(_landTime >= 0.0f && sinceLanding < 0.15f ? 1.0f - sinceLanding / 0.15f : 0.0f);
        }

        private void TurnTowards(Vector3 direction, float dt)
        {
            direction.y = 0.0f;
            if (direction.sqrMagnitude < 0.000001f) return;

            float wanted = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float yaw = TurnSpeed <= 0.0f ? wanted : Mathf.MoveTowardsAngle(_body.rotation.eulerAngles.y, wanted, TurnSpeed * dt);
            _body.MoveRotation(Quaternion.Euler(0.0f, yaw, 0.0f));
        }

        // ---------- jumping ----------

        private void StartJump()
        {
            OffMeshLinkData link = _agent.currentOffMeshLinkData;

            _jumpStart = transform.position;
            _jumpEnd = link.endPos + Vector3.up * _agent.baseOffset;

            Vector3 flat = _jumpEnd - _jumpStart;
            flat.y = 0.0f;
            _jumpDuration = Mathf.Max(0.25f, flat.magnitude / Mathf.Max(0.1f, JumpSpeed));
            _jumpPeak = Mathf.Max(_jumpStart.y, _jumpEnd.y) + JumpArc;
            _jumpTime = 0.0f;
            _mode = Mode.Jumping;
        }

        private void Jump(float dt)
        {
            if (!_agent.enabled)
            {
                Detach();
                return;
            }

            _jumpTime += dt;
            TurnTowards(_jumpEnd - _jumpStart, dt);

            if (_jumpTime < CrouchTime)
            {
                SetSquash(_jumpTime / Mathf.Max(0.01f, CrouchTime));
                return;
            }

            float t = Mathf.Clamp01((_jumpTime - CrouchTime) / _jumpDuration);
            SetSquash(0.0f);

            // a curve through both ends that peaks at _jumpPeak
            Vector3 control = (_jumpStart + _jumpEnd) * 0.5f;
            control.y = 2.0f * _jumpPeak - (_jumpStart.y + _jumpEnd.y) * 0.5f;
            float u = 1.0f - t;
            _body.MovePosition(u * u * _jumpStart + 2.0f * u * t * control + t * t * _jumpEnd);

            if (t >= 1.0f)
            {
                _agent.CompleteOffMeshLink();
                _mode = Mode.Walking;
                _landTime = Time.time;
            }
        }

        private void SetSquash(float amount)
        {
            if (Body == null) return;

            float squash = Squash * Mathf.Clamp01(amount);
            Body.localScale = new Vector3(_bodyScale.x * (1.0f + squash * 0.5f), _bodyScale.y * (1.0f - squash), _bodyScale.z * (1.0f + squash * 0.5f));
        }

        // ---------- landing ----------

        private void Land(float dt)
        {
            _physicsTime += dt;

            if (transform.position.y < KillHeight)
            {
                RaiseStranded();
                return;
            }

            if (_physicsTime < RecoverTime) return;

            if (_body.linearVelocity.magnitude > SettleSpeed)
            {
                _settledTime = 0.0f;
                return;
            }

            _settledTime += dt;

            // landed on NavMesh joined up with home: back to normal. little islands like the top of a wall or the
            // ceiling have NavMesh too, but no way there or back, so they don't count. either way round is enough: a rat
            // that started up on a counter can drop to the floor but never climb back, and the floor is still fine
            bool onMesh = TryFindNavMesh(out Vector3 point);

            if (onMesh && (NeverStranded || !_hasHome || PathExists(point, _home) || PathExists(_home, point)))
            {
                Attach(point);
                return;
            }

            if (_settledTime < StrandedTime) return;

            if (onMesh || NavMeshExists())
            {
                RaiseStranded();
            }
            else if (!_warnedNoNavMesh)
            {
                // no NavMesh baked at all for this agent type. don't kill every rat over a missing bake
                _warnedNoNavMesh = true;
                Debug.LogWarning("NavMeshCritterMover: there is no NavMesh for '" + NavMesh.GetSettingsNameFromID(_agent.agentTypeID) +
                                 "'. Bake one with a NavMesh Surface set to that Agent Type.", this);
            }
        }

        private bool TryFindNavMesh(out Vector3 point)
        {
            Vector3 feet = transform.position - Vector3.up * _agent.baseOffset;

            if (NavMesh.SamplePosition(feet, out NavMeshHit hit, SnapDistance, _filter) && Mathf.Abs(hit.position.y - feet.y) <= SnapDistance)
            {
                point = hit.position;
                return true;
            }

            point = default;
            return false;
        }

        private bool NavMeshExists() => NavMesh.SamplePosition(transform.position, out _, 100.0f, _filter);

        // ---------- orders ----------

        public override bool Launch(Vector3 velocity)
        {
            if (!CanAct || _item.IsHeld) return false;

            Detach();
            _body.isKinematic = false;
            _body.linearVelocity = velocity;
            return true;
        }

        public override void MoveTo(Vector3 point, float speed)
        {
            if (!CanAct) return;

            _agent.speed = speed;
            _agent.isStopped = false;
            _faceUntil = 0.0f;

            if (!_agent.hasPath || (_agent.destination - point).sqrMagnitude > 0.0025f) _agent.SetDestination(point);
        }

        public override void Stop()
        {
            if (!CanAct) return;

            _agent.ResetPath();
            _agent.velocity = Vector3.zero;
        }

        public override void FaceTowards(Vector3 point)
        {
            _facePoint = point;
            _faceUntil = Time.time + 0.2f;
        }

        public override bool TryGetStandPoint(Vector3 near, float searchRadius, out Vector3 point)
        {
            if (NavMesh.SamplePosition(near, out NavMeshHit hit, searchRadius, _filter))
            {
                point = hit.position;
                return true;
            }

            point = default;
            return false;
        }

        public override bool CanReach(Vector3 point, out float pathLength)
        {
            pathLength = 0.0f;
            if (!CanAct) return false;

            if (!NavMesh.CalculatePath(_agent.nextPosition, point, _filter, _path) || _path.status != NavMeshPathStatus.PathComplete) return false;

            Vector3[] corners = _path.corners;
            for (int i = 1; i < corners.Length; i++) pathLength += Vector3.Distance(corners[i - 1], corners[i]);
            return true;
        }

        public override bool TryGetPointToward(Vector3 target, float distance, out Vector3 point, out float pathLength)
        {
            point = default;
            pathLength = 0.0f;
            if (!TryGetStandPoint(target, 0.5f, out Vector3 end) || !CanReach(end, out pathLength)) return false;

            // walk along the route's corners until distance runs out
            Vector3[] corners = _path.corners;
            float left = distance;
            for (int i = 1; i < corners.Length; i++)
            {
                float leg = Vector3.Distance(corners[i - 1], corners[i]);
                if (leg >= left)
                {
                    // a leg can be a jump between levels, so the spot is put back on the ground nearby
                    Vector3 along = Vector3.Lerp(corners[i - 1], corners[i], leg > 0.0001f ? left / leg : 1.0f);
                    if (!TryGetStandPoint(along, 1.0f, out point)) point = corners[i];
                    return true;
                }
                left -= leg;
            }

            point = end;
            return true;
        }

        public override bool TryGetWanderPoint(float radius, bool nearWall, float heightChange, out Vector3 point)
        {
            Vector3 from = CanAct ? _agent.nextPosition - Vector3.up * _agent.baseOffset : transform.position;
            bool changeLevel = Mathf.Abs(heightChange) > 0.01f;

            for (int attempt = 0; attempt < (changeLevel ? 10 : 6); attempt++)
            {
                Vector2 circle = Random.insideUnitCircle * radius;
                Vector3 guess = from + new Vector3(circle.x, heightChange, circle.y);

                // a narrow search for a different level, so it doesn't just find the floor it's already on
                if (!NavMesh.SamplePosition(guess, out NavMeshHit hit, changeLevel ? 0.6f : 1.0f, _filter)) continue;
                if (changeLevel && Mathf.Abs(hit.position.y - from.y) < 0.3f) continue;

                Vector3 candidate = hit.position;

                // the NavMesh's edge is already a body width from the wall, so standing on it hugs the wall
                if (nearWall && NavMesh.FindClosestEdge(candidate, out NavMeshHit edge, _filter) && edge.distance < radius)
                {
                    candidate = edge.position;
                }

                if (CanReach(candidate, out float length) && length <= radius * 3.0f)
                {
                    point = candidate;
                    return true;
                }
            }

            point = default;
            return false;
        }
    }
}
