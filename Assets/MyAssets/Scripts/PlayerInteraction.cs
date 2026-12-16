using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	/// <summary>
	/// Lets the player pick up one Item at a time, use it, throw it or drop it.
	/// Pickup: grabs the item being looked at, or places the held item where its ghost shows if the hand is full (see
	/// PlayerInteraction.Placing.cs).
	/// Use: uses the held item (eat it, call with it, and so on).
	/// Throw: throws the held item the way the camera is facing.
	/// </summary>
	[RequireComponent(typeof(StarterAssetsInputs))]
	[RequireComponent(typeof(PlayerStats))]
	[RequireComponent(typeof(CharacterController))]
	public partial class PlayerInteraction : MonoBehaviour
	{
		[Header("References")]
		[Tooltip("The camera the player looks through. Uses the main camera if left empty")]
		public Transform CameraTransform;
		[Tooltip("Where held items sit. Make this an empty child of the Cinemachine camera target (PlayerCameraRoot) so held items move up and down as you look")]
		public Transform HoldPoint;

		[Header("Pickup")]
		[Tooltip("How far away an item can be picked up from")]
		public float PickupDistance = 3.0f;
		[Tooltip("What the pickup ray can hit. Leave the Player layer out. Anything solid in here blocks pickups behind it")]
		public LayerMask PickupLayers = ~0;
		[Tooltip("When the ray in the middle of the view misses, items this many degrees off centre can still be grabbed, " +
				 "the closest to the middle first. Only ones in plain sight. 0 is the single ray only")]
		[Range(0.0f, 30.0f)] public float PickupConeAngle = 8.0f;

		[Tooltip("How quickly a picked up item moves to the Hold Point. Higher is faster. Around 15 is quick, 40 is almost instant")]
		public float GrabSpeed = 15.0f;

		[Header("Holding Near Walls")]
		[Tooltip("What the held item is kept out of. Facing a wall pulls the item back toward the camera instead of letting it poke into the wall, " +
				 "so it can't be dropped or thrown through. The player's own layer is ignored")]
		public LayerMask HoldBlockers = Physics.DefaultRaycastLayers;
		[Tooltip("Gap kept between the held item and whatever it is pulled back from, in meters")]
		[Min(0.0f)] public float HoldSkin = 0.02f;
		[Tooltip("A pulled back item slides toward a point this far below the camera, so it drops down out of view instead of into your face")]
		[Min(0.0f)] public float TuckDepth = 0.6f;
		[Tooltip("How far a pulled back item can overlap the player's body and still be dropped or thrown, in meters. A small overlap " +
				 "just falls past the player. Anything deeper, like a big crate jammed against a wall, can't be let go of until there's room")]
		[Min(0.0f)] public float MaxReleaseOverlap = 0.1f;

		[Header("Eating and Drinking")]
		[Tooltip("Where an item is brought to while it is being consumed, relative to the camera. Lower Y is closer to the chin, Z is how far in front")]
		public Vector3 MouthOffset = new Vector3(0.0f, -0.18f, 0.45f);
		[Tooltip("Bites per second")]
		public float ChewSpeed = 4.0f;
		[Tooltip("How far the item bobs with each bite, in meters")]
		public float ChewBob = 0.035f;
		[Tooltip("How far the item rocks side to side, in degrees")]
		public float ChewTilt = 8.0f;

		[Header("Wiping")]
		[Tooltip("How long a wipe takes, in seconds: out to the surface, a few circles, and back to the hand. Just for show. " +
				 "The held item can't be dropped, thrown or used again until it's back")]
		[Min(0.05f)] public float WipeDuration = 0.5f;
		[Tooltip("Share of the wipe spent reaching out to the surface, and the same again coming back")]
		[Range(0.05f, 0.45f)] public float WipeReachShare = 0.3f;
		[Tooltip("Size of the circles rubbed on the surface, in meters")]
		[Min(0.0f)] public float WipeCircleRadius = 0.06f;
		[Tooltip("How many circles it rubs in one wipe")]
		[Min(0.0f)] public float WipeCircles = 2.0f;
		[Tooltip("How far off the surface the middle of the item sits while wiping, in meters")]
		[Min(0.0f)] public float WipeSurfaceGap = 0.03f;

		[Header("Sounds")]
		[Tooltip("Plays the held item's pick up, drop, throw and use sounds. Put it on the Hold Point")]
		public AudioSource HandAudio;
		[Tooltip("Plays the held item's eating and drinking sounds. Put it near the camera")]
		public AudioSource MouthAudio;

		/// <summary>True while the player is holding the use button to eat or drink the held item.</summary>
		public bool IsConsuming { get; private set; }

		/// <summary>True while the held paper towel or cloth is out wiping a surface. It can't be dropped or thrown until it's back.</summary>
		public bool IsWiping => _wipeTime < WipeDuration;

		// the wipe: how far through it is, and the spot on the surface it rubs
		private float _wipeTime = float.PositiveInfinity;
		private Vector3 _wipePoint;
		private Vector3 _wipeNormal;

		// where the held item is before the chewing wiggle is added on top
		private Vector3 _heldPosition;
		private Quaternion _heldRotation;
		private bool _atMouth;

		// keeping the held item out of walls: its size, and how far out toward its hold position it is (0 is tucked under the camera, 1 all the way)
		private Bounds _heldBounds;
		private float _holdReach = 1.0f;
		private readonly Collider[] _overlaps = new Collider[16];
		private const int ReachSteps = 8;

		/// <summary>
		/// False when the held item has been pulled back so far that it would be inside the player, e.g. a big crate held up
		/// against a wall. It can't be dropped or thrown until there's room.
		/// </summary>
		public bool CanReleaseHeldItem { get; private set; } = true;
		public event Action<bool> OnCanReleaseChanged;

		[Header("Debug")]
		[Tooltip("Logs the input setup, what the pickup ray hits, and every pickup, use, throw and drop. Turn off once everything works")]
		public bool DebugLogging = true;
		[Tooltip("Shows a readout of the inputs and the pickup ray on screen, and draws the ray in the Scene view (and the Game view with Gizmos on)")]
		public bool ShowDebugOverlay = true;

		/// <summary>The item being looked at that could be picked up, or null. Handy for a "Press E to pick up" prompt.</summary>
		public Item LookedAtItem { get; private set; }

		/// <summary>The item currently in the player's hand, or null.</summary>
		public Item HeldItem { get; private set; }

		/// <summary>Something like a computer that is being looked at and can be used with the pickup key, or null.</summary>
		public IInteractable LookedAtInteractable { get; private set; }

		/// <summary>The crate being looked at, or null. Set whether or not the hands are full, so items can be put in it.</summary>
		public Crate LookedAtCrate { get; private set; }

		/// <summary>Something like a mailbox being looked at while holding an item it takes, or null.</summary>
		public IHeldItemReceiver LookedAtReceiver { get; private set; }

		/// <summary>The computer the player is sitting at, or null. Set by ComputerTerminal. Hands are out of action meanwhile.</summary>
		public ComputerTerminal UsingComputer { get; set; }

		public event Action<Item> OnLookedAtItemChanged;
		public event Action<Item> OnHeldItemChanged;
		public event Action<IInteractable> OnLookedAtInteractableChanged;
		public event Action<Crate> OnLookedAtCrateChanged;
		public event Action<IHeldItemReceiver> OnLookedAtReceiverChanged;

		private StarterAssetsInputs _input;
		private PlayerStats _stats;
		private CharacterController _controller;
		private PlayerActions _actions;
		private PassOut _passOut;
		private Collider[] _playerColliders;
		private Transform _camera;

		// debug
		private string _lastPress = "none yet";
		private float _lastPressTime;
		private string _debugRayResult = "(no ray yet)";
		private Collider _lastLoggedHitCollider;

		private void Awake()
		{
			_input = GetComponent<StarterAssetsInputs>();
			_stats = GetComponent<PlayerStats>();
			_controller = GetComponent<CharacterController>();
			_actions = GetComponent<PlayerActions>();
			_passOut = GetComponent<PassOut>();
			_playerColliders = GetComponentsInChildren<Collider>();

			if (CameraTransform != null)
			{
				_camera = CameraTransform;
			}
			else if (Camera.main != null)
			{
				_camera = Camera.main.transform;
			}
		}

		private void Start()
		{
			if (_camera == null) Debug.LogWarning("PlayerInteraction: no camera found. Assign Camera Transform or tag your camera MainCamera.", this);
			if (HoldPoint == null) Debug.LogWarning("PlayerInteraction: no Hold Point assigned, so items can't be picked up.", this);
			if (HandAudio == null) Debug.LogError("PlayerInteraction: no Hand Audio assigned, so pick up, throw and use sounds play from the pool instead.", this);
			if (MouthAudio == null) Debug.LogError("PlayerInteraction: no Mouth Audio assigned, so eating and drinking sounds can't play.", this);
			SoundManager.Route(HandAudio, SoundGroup.Player);
			SoundManager.Route(MouthAudio, SoundGroup.Player);

			if (DebugLogging)
			{
				LogInputSetup();
			}
		}

		/// <summary>Throws away any presses not acted on yet, for when they were meant for something else.</summary>
		public void ForgetPresses()
		{
			if (_input == null) return;
			_input.pickup = false;
			_input.use = false;
			_input.throwItem = false;
		}

		private void Update()
		{
			// holding something nasty slowly makes the player sick
			if (HeldItem != null && HeldItem.SicknessWhileHeld != 0.0f)
			{
				_stats.AddSickness(HeldItem.SicknessWhileHeld * Time.deltaTime);
			}

			// the input script sets these to true when a button is pressed. Read them and clear them straight away,
			// so each press is only acted on once and a press can't get stuck on
			bool pickupPressed = _input.pickup;
			bool usePressed = _input.use;
			bool throwPressed = _input.throwItem;
			_input.pickup = false;
			_input.use = false;
			_input.throwItem = false;

			if (pickupPressed) RecordPress("Pickup");
			if (usePressed) RecordPress("Use");
			if (throwPressed) RecordPress("Throw");

			// the computer reads the mouse itself while it is in use
			if (UsingComputer != null)
			{
				ClearLookedAtItem();
				return;
			}

			// passed out: nothing can be looked at, picked up or used. PassOut empties the hands as it starts,
			// and puts the bill in them while the screen is dark, so nothing is dropped here
			if (_passOut != null && _passOut.IsOut)
			{
				ClearLookedAtItem();
				return;
			}

			// while vomiting the player lets go of whatever they have, and can't pick up, use or eat anything.
			// the presses were cleared above, so nothing is saved up for afterwards
			if (_actions != null && _actions.IsVomiting)
			{
				// dropping also stops any eating. a part eaten item keeps the HP it has left
				if (HeldItem != null) DropHeldItem();
				ClearLookedAtItem();
				return;
			}

			// the camera may not have existed yet when this script woke up
			if (_camera == null && Camera.main != null)
			{
				_camera = Camera.main.transform;
			}

			if (_camera == null || HoldPoint == null)
			{
				if (DebugLogging && (pickupPressed || usePressed || throwPressed))
				{
					Debug.LogWarning("PlayerInteraction: a button was pressed but the camera or Hold Point is missing, so nothing happened.", this);
				}

				return;
			}

			UpdateLookedAtItem();
			UpdatePlacement();
			UpdateWaterDrinking(usePressed);

			// the paper towel is out on the surface: it comes back before it can be let go of or used again
			if (IsWiping && HeldItem != null)
			{
				pickupPressed = false;
				throwPressed = false;
				usePressed = false;
			}

			if (DebugLogging)
			{
				string hands = HeldItem != null ? "holding '" + HeldItem.name + "'" : "hands empty";
				if (pickupPressed) Debug.Log("PlayerInteraction: Pickup pressed, " + hands + ". Ray: " + _debugRayResult, this);
				if (usePressed) Debug.Log("PlayerInteraction: Use pressed, " + hands + ".", this);
				if (throwPressed) Debug.Log("PlayerInteraction: Throw pressed, " + hands + ".", this);
			}

			if (HeldItem == null)
			{
				// a crate with something in it: pickup takes out the last thing put in, and throw lifts the crate itself.
				// an empty crate is picked up like anything else
				bool fullCrate = LookedAtCrate != null && LookedAtCrate.Count > 0;
				if (pickupPressed && fullCrate)
				{
					TakeFromCrate(LookedAtCrate);
				}
				else if (throwPressed && fullCrate && LookedAtItem != null)
				{
					PickUp(LookedAtItem);
				}
				else if (pickupPressed && LookedAtItem != null)
				{
					PickUp(LookedAtItem);
				}
				else if (pickupPressed && LookedAtInteractable != null)
				{
					if (DebugLogging) Debug.Log("PlayerInteraction: using '" + LookedAtInteractable.InteractName + "'.", this);
					if (LookedAtInteractable is IInteractableNow now && !now.CanInteractNow)
					{
						PlaytestLog.Blocked(LookedAtInteractable.InteractName + ": " + LookedAtInteractable.InteractPrompt);
					}
					LookedAtInteractable.Interact(this);
				}

				return;
			}

			if (pickupPressed && LookedAtReceiver != null)
			{
				// aiming at something that takes the held item, like a mailbox. pickup hands it over, if it will take it now
				if (LookedAtReceiver.CanReceive(HeldItem))
				{
					if (DebugLogging) Debug.Log("PlayerInteraction: handed over '" + HeldItem.name + "'.", HeldItem);
					LookedAtReceiver.Receive(this, HeldItem);
					ReplaceHeldItem(null);
				}
			}
			else if (pickupPressed && LookedAtCrate != null && LookedAtCrate.CanStore(HeldItem))
			{
				// aiming at a crate with room, pickup puts the held item in instead of dropping it. use still uses it
				PutHeldItemInCrate(LookedAtCrate);
			}
			else if (usePressed || (!HeldItem.HoldToConsume && HeldItem.TryGetComponent(out IUseWhileHeld automatic) && automatic.UseWhileHeld && IsUseHeld()))
			{
				// food and drink are eaten over time while the button stays down. everything else is used straight away.
				// a fresh press is needed to start, so holding the button doesn't carry on into the next item.
				// fully drunk, a fresh press sometimes fumbles it and throws it instead (an automatic gun's held fire doesn't roll)
				if (usePressed && CanReleaseHeldItem && DrunkEffects.RollThrowInsteadOfUse())
				{
					if (DebugLogging) Debug.Log("PlayerInteraction: too drunk, threw '" + HeldItem.name + "' instead of using it.", HeldItem);
					ThrowHeldItem();
				}
				else if (HeldItem.HoldToConsume)
				{
					if (HeldItem.BittenPrefab != null) SwapForBitten();
					IsConsuming = true;
				}
				else UseHeldItem();
			}
			else if (pickupPressed && PlaceInsteadOfDrop && CanPlaceHeldItem)
			{
				// set it down where the ghost shows. this works even while it's pushed back against a wall, as the spot is
				// worked out to be clear of everything. with nowhere to put it (no ghost), it's dropped from the hand below
				PlaceHeldItem();
			}
			else if ((throwPressed || pickupPressed) && !CanReleaseHeldItem)
			{
				// pulled back so far it would end up inside the player. step back from the wall first
				if (DebugLogging) Debug.Log("PlayerInteraction: no room to let go of '" + HeldItem.name + "' here.", this);
			}
			else if (throwPressed)
			{
				ThrowHeldItem();
			}
			else if (pickupPressed)
			{
				DropHeldItem();
			}

			UpdateConsuming();
		}

		// the first bite turns some items into something else (a live rat into a dead one), which is what gets eaten
		private void SwapForBitten()
		{
			Item old = HeldItem;

			if (old.BittenPrefab.GetComponent<Item>() == null)
			{
				Debug.LogWarning("PlayerInteraction: the Bitten Prefab on '" + old.name + "' has no Item, so it can't be held.", old);
				return;
			}

			// biting a live rat kills it, which the player gets the credit for
			CritterBrain critter = old.GetComponent<CritterBrain>();
			if (critter != null) critter.KilledByPlayer();

			GameObject bitten = Instantiate(old.BittenPrefab, old.transform.position, old.transform.rotation);
			ReplaceHeldItem(bitten.GetComponent<Item>());
		}

		/// <summary>Swaps the held item for another one straight into the hand, like food turning dirty. The old one is destroyed.</summary>
		public void ReplaceHeldItem(Item replacement)
		{
			Item old = HeldItem;
			HeldItem = null;

			if (old != null)
			{
				// switched off first so it does nothing more in the frame before it is destroyed
				old.gameObject.SetActive(false);
				Destroy(old.gameObject);
			}

			if (replacement != null) PickUp(replacement, false);
			else OnHeldItemChanged?.Invoke(null);
		}

		private void UpdateConsuming()
		{
			if (!IsConsuming) return;

			if (HeldItem == null || !HeldItem.HoldToConsume || !IsUseHeld())
			{
				IsConsuming = false;
				_atMouth = false;
				return;
			}

			// nothing is eaten until the item has got to the mouth
			// upgrades make it go down faster, for the same amount of good
			if (_atMouth && HeldItem.ConsumeTick(_stats, Time.deltaTime * (HeldItem.IsDrink ? _stats.DrinkSpeed : HeldItem.IsEaten ? _stats.EatSpeed : 1.0f)))
			{
				FinishConsuming();
			}
		}

		private bool IsUseHeld()
		{
#if ENABLE_INPUT_SYSTEM
			// the input script only reports the press, so ask the action whether the button is still down
			UnityEngine.InputSystem.PlayerInput playerInput = GetComponent<UnityEngine.InputSystem.PlayerInput>();
			UnityEngine.InputSystem.InputAction use = playerInput != null ? playerInput.actions.FindAction("Use") : null;
			return use != null && use.IsPressed();
#else
			return false;
#endif
		}

		private void FinishConsuming()
		{
			Item item = HeldItem;
			Transform old = item.transform;
			GameObject replacementPrefab = item.ReplacementPrefab;

			IsConsuming = false;
			_atMouth = false;
			HeldItem = null;

			GameObject replacement = replacementPrefab != null ? Instantiate(replacementPrefab, old.position, old.rotation) : null;

			if (DebugLogging) Debug.Log("PlayerInteraction: finished '" + item.name + "'.", this);

			SoundManager.StopLoop(MouthAudio);
			item.PlaySound(ItemSound.Consumed, MouthAudio);

			Destroy(item.gameObject);

			// what is left over stays in the hand if it can be held
			Item leftover = replacement != null ? replacement.GetComponent<Item>() : null;

			if (leftover != null) PickUp(leftover, false);
			else OnHeldItemChanged?.Invoke(null);
		}

		private void LateUpdate()
		{
			UpdateMouthSound();
			UpdateGhost();

			if (HeldItem == null || HoldPoint == null)
			{
				SetCanRelease(true);
				return;
			}

			// glide the held item to its hold position, or to the mouth while it is being consumed. The item is a child of
			// the Hold Point, so this is in local space. the exponential blend gives the same feel at any frame rate
			Transform held = HeldItem.transform;
			Vector3 targetPosition = HeldItem.HoldPosition;
			Quaternion targetRotation = Quaternion.Euler(HeldItem.HoldRotation);

			if (IsConsuming && _camera != null)
			{
				targetPosition = HoldPoint.InverseTransformPoint(_camera.TransformPoint(MouthOffset + HeldItem.MouthPosition));
				targetRotation = Quaternion.Euler(HeldItem.MouthRotation) * targetRotation;
			}

			float blend = 1.0f - Mathf.Exp(-GrabSpeed * Time.deltaTime);
			_heldPosition = Vector3.Lerp(_heldPosition, targetPosition, blend);
			_heldRotation = Quaternion.Slerp(_heldRotation, targetRotation, blend);

			// close enough, so settle exactly instead of easing forever
			if ((_heldPosition - targetPosition).sqrMagnitude < 0.000001f &&
				Quaternion.Angle(_heldRotation, targetRotation) < 0.1f)
			{
				_heldPosition = targetPosition;
				_heldRotation = targetRotation;
			}

			Vector3 position = KeepOutOfWalls(_heldPosition, _heldRotation, blend);
			Quaternion rotation = _heldRotation;
			position = ApplyWipe(position, rotation);

			_atMouth = IsConsuming && (_heldPosition - targetPosition).sqrMagnitude < 0.05f * 0.05f;

			if (_atMouth && _camera != null)
			{
				// chewing wiggle: a quick bob up and down with a smaller sway and rock
				float phase = Time.time * ChewSpeed * Mathf.PI;
				Vector3 wiggle = new Vector3(Mathf.Sin(phase * 0.5f) * ChewBob * 0.35f, Mathf.Abs(Mathf.Sin(phase)) * ChewBob, 0.0f);

				position += HoldPoint.InverseTransformVector(_camera.TransformVector(wiggle));
				rotation *= Quaternion.Euler(0.0f, 0.0f, Mathf.Sin(phase) * ChewTilt);
			}

			held.localPosition = position;
			held.localRotation = rotation;
		}

		private void StartWipe(Vector3 point, Vector3 normal)
		{
			_wipeTime = 0.0f;
			_wipePoint = point;
			_wipeNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
		}

		// moves the held item out to the wiped spot, rubs a few circles on it and brings it back, all on top of where it's
		// held. only for show: held items have their colliders off, so it passes through anything on the way. takes and
		// returns a position local to the Hold Point
		private Vector3 ApplyWipe(Vector3 localPosition, Quaternion localRotation)
		{
			if (!IsWiping) return localPosition;
			if (HeldItem == null) { _wipeTime = float.PositiveInfinity; return localPosition; }

			_wipeTime += Time.deltaTime;
			float t = Mathf.Clamp01(_wipeTime / WipeDuration);

			// out, rub, back: 0 at the hand, 1 on the surface, eased at both ends
			float reach = Mathf.Clamp(WipeReachShare, 0.05f, 0.45f);
			float amount = t < reach ? t / reach : t > 1.0f - reach ? (1.0f - t) / reach : 1.0f;
			amount = Mathf.SmoothStep(0.0f, 1.0f, amount);

			// circles flat on the surface, around the wiped spot
			Vector3 side = Vector3.Cross(_wipeNormal, Mathf.Abs(_wipeNormal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
			Vector3 across = Vector3.Cross(_wipeNormal, side);
			float angle = t * WipeCircles * Mathf.PI * 2.0f;
			Vector3 circle = (side * Mathf.Cos(angle) + across * Mathf.Sin(angle)) * WipeCircleRadius;

			// the item's pivot isn't always its middle, so aim its middle at the spot
			Vector3 middleOffset = HoldPoint.rotation * (localRotation * _heldBounds.center);
			Vector3 onSurface = _wipePoint + _wipeNormal * WipeSurfaceGap + circle - middleOffset;

			Vector3 inHand = HoldPoint.TransformPoint(localPosition);
			return HoldPoint.InverseTransformPoint(Vector3.Lerp(inHand, onSurface, amount));
		}

		// slides the held item back along the line from where it wants to be to a point under the camera, stopping at the
		// furthest spot where it fits without touching anything. it backs off at once and eases out again. takes and
		// returns a position local to the Hold Point
		private Vector3 KeepOutOfWalls(Vector3 localPosition, Quaternion localRotation, float blend)
		{
			if (_camera == null)
			{
				SetCanRelease(true);
				return localPosition;
			}

			int blockMask = HoldBlockers & ~(1 << gameObject.layer);
			Quaternion rotation = HoldPoint.rotation * localRotation;
			Vector3 middleOffset = rotation * _heldBounds.center;
			// "down" is down on screen, so the item drops out the bottom of the view whichever way the player is looking
			Vector3 origin = _camera.position - _camera.up * TuckDepth;
			Vector3 path = HoldPoint.TransformPoint(localPosition) + middleOffset - origin;
			float length = path.magnitude;
			// the item's size plus the gap to keep
			Vector3 extents = Vector3.Max(_heldBounds.extents, Vector3.one * 0.005f) + Vector3.one * HoldSkin;

			// a thin wall between the tuck point and the hold position is as far out as it can go, even if the item would fit past it
			float maxReach = 1.0f;
			if (length > 0.001f && Physics.Raycast(origin, path / length, out RaycastHit hit, length, blockMask, QueryTriggerInteraction.Ignore))
			{
				maxReach = Mathf.Clamp01((hit.distance - HoldSkin) / length);
			}

			// the furthest spot that fits: step back toward the camera until it does, then close in on the edge
			float best = -1.0f;

			if (Fits(origin + path * maxReach, extents, rotation, blockMask))
			{
				best = maxReach;
			}
			else
			{
				float blocked = maxReach;

				for (int i = 1; i <= ReachSteps; i++)
				{
					float reach = maxReach * (1.0f - (float)i / ReachSteps);
					if (Fits(origin + path * reach, extents, rotation, blockMask)) { best = reach; break; }
					blocked = reach;
				}

				for (int i = 0; best >= 0.0f && i < 4; i++)
				{
					float middle = (best + blocked) * 0.5f;
					if (Fits(origin + path * middle, extents, rotation, blockMask)) best = middle;
					else blocked = middle;
				}
			}

			// nowhere fits at all (squeezed against a wall): tuck it right down under the camera, out of sight
			float wanted = best >= 0.0f ? best : 0.0f;
			_holdReach = wanted < _holdReach ? wanted : Mathf.Lerp(_holdReach, wanted, blend);

			Vector3 placed = origin + path * _holdReach;

			// letting go here would leave it inside the player (or inside a wall). only the overlap the wall pushing added counts:
			// looking up or down puts the hold position over or into the player anyway, and that has always been fine to let go
			float normalOverlap = Mathf.Max(0.0f, PlayerOverlap(origin + path, extents, rotation));
			SetCanRelease(best >= 0.0f && PlayerOverlap(placed, extents, rotation) - normalOverlap <= MaxReleaseOverlap);

			return HoldPoint.InverseTransformPoint(placed - middleOffset);
		}

		private bool Fits(Vector3 middle, Vector3 extents, Quaternion rotation, int mask)
		{
			return Physics.OverlapBoxNonAlloc(middle, extents, _overlaps, rotation, mask, QueryTriggerInteraction.Ignore) == 0;
		}

		// how far the item's box reaches into the player's capsule, sideways. 0 or less is not touching
		private float PlayerOverlap(Vector3 middle, Vector3 extents, Quaternion rotation)
		{
			Vector3 axis = transform.TransformPoint(_controller.center);

			// wholly above the player's head or below their feet isn't touching, however close sideways
			Matrix4x4 turn = Matrix4x4.Rotate(rotation);
			float halfHeight = Mathf.Abs(turn.m10) * extents.x + Mathf.Abs(turn.m11) * extents.y + Mathf.Abs(turn.m12) * extents.z;
			float playerHalfHeight = _controller.height * 0.5f * transform.lossyScale.y;
			if (middle.y - halfHeight > axis.y + playerHalfHeight || middle.y + halfHeight < axis.y - playerHalfHeight) return -1.0f;

			axis.y = middle.y;

			// the nearest point of the box to the middle of the player, at the item's height
			Vector3 local = Quaternion.Inverse(rotation) * (axis - middle);
			Vector3 nearest = middle + rotation * Vector3.Max(-extents, Vector3.Min(extents, local));
			Vector3 flat = nearest - axis;
			flat.y = 0.0f;

			return _controller.radius - flat.magnitude;
		}

		private void SetCanRelease(bool canRelease)
		{
			if (canRelease == CanReleaseHeldItem) return;

			CanReleaseHeldItem = canRelease;
			OnCanReleaseChanged?.Invoke(canRelease);
		}

		// hides the pickup prompt and item name
		private void ClearLookedAtItem()
		{
			ClearWater();
			ClearPlacement();
			SetLookedAtInteractable(null);
			SetLookedAtCrate(null);
			SetLookedAtReceiver(null);

			if (LookedAtItem == null) return;

			LookedAtItem = null;
			OnLookedAtItemChanged?.Invoke(null);
		}

		private void SetLookedAtCrate(Crate crate)
		{
			if (crate == LookedAtCrate) return;

			LookedAtCrate = crate;
			OnLookedAtCrateChanged?.Invoke(crate);
		}

		private void SetLookedAtReceiver(IHeldItemReceiver receiver)
		{
			if (receiver == LookedAtReceiver) return;

			LookedAtReceiver = receiver;
			OnLookedAtReceiverChanged?.Invoke(receiver);
		}

		private void SetLookedAtInteractable(IInteractable interactable)
		{
			if (interactable == LookedAtInteractable) return;

			LookedAtInteractable = interactable;
			OnLookedAtInteractableChanged?.Invoke(interactable);
		}

		private void UpdateLookedAtItem()
		{
			Item found = null;
			Crate crate = null;

			// the held item's colliders are off, so the ray goes past it
			bool didHit = Physics.Raycast(_camera.position, _camera.forward, out RaycastHit hit, PickupDistance, PickupLayers, QueryTriggerInteraction.Ignore);

			if (didHit)
			{
				Item hitItem = hit.collider.GetComponentInParent<Item>();
				if (hitItem != null) crate = hitItem.AsCrate;
				else
				{
					// into an open fridge: the shelf nearest where the ray landed. with empty hands only if there's something
					// on it to take, so loose things nearby can still be picked up
					Fridge fridge = hit.collider.GetComponentInParent<Fridge>();
					Crate shelf = fridge != null && fridge.PlayerNear ? fridge.ShelfAt(hit.point) : null;
					if (shelf != null && (HeldItem != null || shelf.Count > 0)) crate = shelf;
				}

				// only something to pick up while the hands are empty. a crate is still noticed while holding something,
				// so the held item can be put in it
				if (HeldItem == null) found = hitItem;
			}

			// the ray missed every item: look a little around it, unless it's right on something like the computer or mailbox
			bool onFixedThing = didHit && (hit.collider.GetComponentInParent<IInteractable>() != null || hit.collider.GetComponentInParent<IHeldItemReceiver>() != null);
			if (found == null && crate == null && !onFixedThing)
			{
				Item near = FindItemInCone(HeldItem != null);
				if (near != null)
				{
					crate = near.AsCrate;
					if (HeldItem == null) found = near;
				}
			}

			SetLookedAtCrate(crate);

			// things like computers, only when no item is in the way
			IInteractable interactable = didHit && HeldItem == null && found == null ? hit.collider.GetComponentInParent<IInteractable>() : null;
			SetLookedAtInteractable(interactable);

			// things that take the held item, like a mailbox, only when it would take this item at all
			IHeldItemReceiver receiver = didHit && HeldItem != null ? hit.collider.GetComponentInParent<IHeldItemReceiver>() : null;
			if (receiver != null && string.IsNullOrEmpty(receiver.ReceivePrompt(HeldItem))) receiver = null;
			SetLookedAtReceiver(receiver);

			if (found != LookedAtItem)
			{
				LookedAtItem = found;
				OnLookedAtItemChanged?.Invoke(LookedAtItem);
			}

			if (DebugLogging || ShowDebugOverlay)
			{
				UpdateDebugRay(didHit, hit, found);
			}
		}

		// the item closest to the middle of the view within Pickup Cone Angle and reach, that nothing solid hides.
		// cratesOnly: while holding something, only a crate to put it in counts
		private Item FindItemInCone(bool cratesOnly)
		{
			if (PickupConeAngle <= 0.0f) return null;

			Vector3 eye = _camera.position;
			Vector3 forward = _camera.forward;
			Item best = null;
			float bestAngle = PickupConeAngle;

			for (int i = 0; i < Item.All.Count; i++)
			{
				Item item = Item.All[i];
				if (item == null || item == HeldItem || item.IsHeld || item.InContainer || !item.isActiveAndEnabled) continue;
				if (cratesOnly && item.AsCrate == null) continue;

				// the part of the item nearest the ray, so a long thing counts from its closest end
				if (!WorldBounds(item, out Bounds bounds)) continue;
				float along = Mathf.Clamp(Vector3.Dot(bounds.center - eye, forward), 0.0f, PickupDistance);
				Vector3 point = bounds.ClosestPoint(eye + forward * along);
				Vector3 toPoint = point - eye;
				float distance = toPoint.magnitude;
				if (distance > PickupDistance || distance < 0.0001f) continue;

				float angle = Vector3.Angle(forward, toPoint);
				if (angle >= bestAngle) continue;

				// in plain sight: the first thing between the eye and the item has to be the item itself
				Vector3 aim = bounds.center - eye;
				if (Physics.Raycast(eye, aim.normalized, out RaycastHit sight, aim.magnitude + 0.5f, PickupLayers, QueryTriggerInteraction.Ignore) &&
					sight.collider.GetComponentInParent<Item>() != item) continue;

				best = item;
				bestAngle = angle;
			}

			return best;
		}

		// the box around an item's solid colliders, in world space. false if it has none switched on
		private static bool WorldBounds(Item item, out Bounds bounds)
		{
			bounds = default;
			bool found = false;

			foreach (Collider part in item.GetComponentsInChildren<Collider>())
			{
				if (!part.enabled || part.isTrigger) continue;
				if (!found) { bounds = part.bounds; found = true; }
				else bounds.Encapsulate(part.bounds);
			}

			return found;
		}

		// the eating or drinking loop plays while the item is at the mouth
		private void UpdateMouthSound()
		{
			if (IsDrinkingWater)
			{
				PlayWaterSound();
			}
			else if (IsConsuming && _atMouth && HeldItem != null)
			{
				SoundEvent loop = HeldItem.FindOrReport(ItemSound.Consuming);
				if (loop != null) SoundManager.StartLoop(MouthAudio, loop, HeldItem, "Item Sounds > Consuming");
			}
			else
			{
				SoundManager.StopLoop(MouthAudio);
			}
		}

		// playSound is off when an item is swapped into the hand by the game (a bitten rat, a leftover wrapper)
		private void PickUp(Item item, bool playSound = true)
		{
			HeldItem = item;
			_heldBounds = item.GetVisualBounds();
			_placeBounds = PlacementBounds(item);
			_holdReach = 1.0f;
			if (playSound) item.PlaySound(ItemSound.PickUp, HandAudio);
			item.Grab(HoldPoint);
			_heldPosition = item.transform.localPosition;
			_heldRotation = item.transform.localRotation;
			IsConsuming = false;
			_atMouth = false;
			OnHeldItemChanged?.Invoke(HeldItem);

			if (DebugLogging) Debug.Log("PlayerInteraction: picked up '" + item.name + "'.", item);
		}

		private void UseHeldItem()
		{
			Item item = HeldItem;
			bool consumed = item.Use(_stats);

			// only sounds like it worked if it did. paper towels with nothing to clean stay quiet
			if (item.LastUseWorked && !(item.TryGetComponent(out IPlaysOwnUseSound own) && own.PlaysOwnUseSound)) item.PlaySound(ItemSound.Use, HandAudio);

			// a paper towel or cloth that cleaned something reaches out and rubs the spot
			TissueRoll wiper = item.GetComponent<TissueRoll>();
			if (!consumed && wiper != null && wiper.LastUseWorked) StartWipe(wiper.LastCleanPoint, wiper.LastCleanNormal);

			if (DebugLogging) Debug.Log("PlayerInteraction: used '" + item.name + "'" + (consumed ? " (consumed)." : "."), item);

			if (consumed)
			{
				HeldItem = null;
				Destroy(item.gameObject);
				OnHeldItemChanged?.Invoke(null);
			}
		}

		private void ThrowHeldItem()
		{
			// a bill gets balled up on the way out, so it's the ball that's thrown
			if (HeldItem.TryGetComponent(out Crumple crumple) && crumple.CrumpledPrefab != null)
			{
				HeldItem.PlaySound(ItemSound.Use, HandAudio);
				crumple.OnUse(_stats);
				if (HeldItem == null) return;
			}

			// the throw adds the player's own movement, so throws feel right while running
			Vector3 velocity = _camera.forward * HeldItem.ThrowSpeed + _controller.velocity;

			if (DebugLogging) Debug.Log("PlayerInteraction: threw '" + HeldItem.name + "' at " + velocity.magnitude.ToString("F1") + " m/s.", HeldItem);

			Item thrown = HeldItem;
			thrown.PlaySound(ItemSound.Throw, HandAudio);
			ReleaseHeldItem(velocity);
			thrown.NotifyThrown(velocity);
		}

		private void DropHeldItem()
		{
			if (DebugLogging) Debug.Log("PlayerInteraction: dropped '" + HeldItem.name + "'.", HeldItem);

			HeldItem.PlaySound(ItemSound.Drop, HandAudio);

			// just keep the player's movement, so the item doesn't get left behind
			ReleaseHeldItem(_controller.velocity);
		}

		/// <summary>Lets go of whatever is held, even where it normally couldn't be dropped. Stops any eating.</summary>
		public void ForceDrop()
		{
			if (HeldItem == null) return;

			DropHeldItem();
			SoundManager.StopLoop(MouthAudio);
		}

		/// <summary>Puts an item straight into the player's hand, quietly, like the game handing it to them. Drops anything already held.</summary>
		public void GiveItem(Item item)
		{
			if (item == null) return;

			ForceDrop();
			PickUp(item, false);
		}

		private void TakeFromCrate(Crate crate)
		{
			Item item = crate.TakeLast();
			if (item == null) return;

			if (DebugLogging) Debug.Log("PlayerInteraction: took '" + item.name + "' out of '" + crate.name + "'.", crate);
			PickUp(item);
		}

		private void PutHeldItemInCrate(Crate crate)
		{
			Item item = HeldItem;
			if (DebugLogging) Debug.Log("PlayerInteraction: put '" + item.name + "' in '" + crate.name + "'.", crate);

			item.PlaySound(ItemSound.Drop, HandAudio);
			ReleaseHeldItem(Vector3.zero);
			crate.Store(item);
		}

		private void ReleaseHeldItem(Vector3 velocity)
		{
			Item item = HeldItem;
			HeldItem = null;
			IsConsuming = false;
			_atMouth = false;
			item.Release(velocity, _playerColliders);
			OnHeldItemChanged?.Invoke(null);
		}

		// -------------------------------------
		// Debug helpers

		private void RecordPress(string buttonName)
		{
			_lastPress = buttonName;
			_lastPressTime = Time.time;
		}

		private void LogInputSetup()
		{
#if ENABLE_INPUT_SYSTEM
			PlayerInput playerInput = GetComponent<PlayerInput>();

			if (playerInput == null)
			{
				Debug.LogWarning("PlayerInteraction: there is no PlayerInput component on the player, so no input will arrive.", this);
				return;
			}

			bool allGood = true;

			if (playerInput.notificationBehavior != PlayerNotifications.SendMessages)
			{
				allGood = false;
				Debug.LogWarning("PlayerInteraction: the PlayerInput Behavior is '" + playerInput.notificationBehavior + "'. It needs to be 'Send Messages' for OnPickup, OnUse and OnThrow to be called.", this);
			}

			if (playerInput.actions == null)
			{
				Debug.LogWarning("PlayerInteraction: the PlayerInput has no Actions asset assigned.", this);
				return;
			}

			string[] actionNames = { "Pickup", "Use", "Throw" };

			for (int i = 0; i < actionNames.Length; i++)
			{
				if (playerInput.actions.FindAction(actionNames[i]) == null)
				{
					allGood = false;
					Debug.LogWarning("PlayerInteraction: the PlayerInput's actions asset '" + playerInput.actions.name + "' has no action named '" + actionNames[i] + "'. Check the spelling, and that the asset was saved after adding it.", this);
				}
			}

			if (allGood)
			{
				Debug.Log("PlayerInteraction: input setup looks fine (Send Messages, and the Pickup, Use and Throw actions exist in '" + playerInput.actions.name + "').", this);
			}
#else
			Debug.LogWarning("PlayerInteraction: the Input System package isn't active (ENABLE_INPUT_SYSTEM is not defined), so OnPickup, OnUse and OnThrow won't be called.", this);
#endif
		}

		private void UpdateDebugRay(bool didHit, RaycastHit hit, Item found)
		{
			Color rayColor;

			if (HeldItem != null)
			{
				_debugRayResult = "holding '" + HeldItem.name + "', so the pickup ray is off";
				rayColor = Color.gray;
			}
			else if (!didHit)
			{
				_debugRayResult = "nothing hit within " + PickupDistance + " m (check Pickup Distance, Pickup Layers, and that the item has a Collider that isn't a trigger)";
				rayColor = Color.red;
			}
			else if (found == null)
			{
				_debugRayResult = "hit '" + hit.collider.name + "' (layer '" + LayerMask.LayerToName(hit.collider.gameObject.layer) + "') at " + hit.distance.ToString("F2") + " m, but there is no Item script on it or its parents";
				rayColor = Color.yellow;
			}
			else
			{
				_debugRayResult = "hit Item '" + found.name + "' at " + hit.distance.ToString("F2") + " m";
				rayColor = Color.green;
			}

			Debug.DrawRay(_camera.position, _camera.forward * PickupDistance, rayColor);

			// only log when the thing being hit changes, so the console doesn't flood
			Collider hitCollider = (HeldItem == null && didHit) ? hit.collider : null;

			if (DebugLogging && hitCollider != _lastLoggedHitCollider)
			{
				_lastLoggedHitCollider = hitCollider;
				Debug.Log("PlayerInteraction: pickup ray " + _debugRayResult + ".", this);
			}
		}

		private void OnGUI()
		{
			if (!ShowDebugOverlay || _input == null) return;

			GUILayout.BeginArea(new Rect(10, 10, 540, 210), GUI.skin.box);
			GUILayout.Label("PlayerInteraction debug");
			GUILayout.Label("Camera: " + (_camera != null ? _camera.name : "NONE") + "     Hold Point: " + (HoldPoint != null ? HoldPoint.name : "NONE"));
			GUILayout.Label("Last button press seen: " + _lastPress + (_lastPressTime > 0.0f ? " (" + (Time.time - _lastPressTime).ToString("F1") + " s ago)" : ""));
			GUILayout.Label("Ray: " + _debugRayResult);
			GUILayout.Label("Looking at: " + (LookedAtItem != null ? LookedAtItem.name : "-") + "     Holding: " + (HeldItem != null ? HeldItem.name : "-"));
			if (HeldItem != null) GUILayout.Label("Place: " + PlaceDebug);
			GUILayout.EndArea();
		}
	}
}