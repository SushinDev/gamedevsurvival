using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarterAssets
{
	/// <summary>
	/// Placing: while an item is held, a see-through ghost of it shows where the pickup key will set it down. It sits on
	/// whatever flat enough surface is being aimed at (floors, tables, slopes, the tops of other things, but not walls),
	/// stands upright and faces the player. If it would poke into a wall or anything else, it's moved out sideways or
	/// lifted on top, so it's never placed inside something. With nowhere to put it, there's no ghost and the pickup key
	/// does nothing. This works even while the held item is pushed back against a wall. Throwing is unchanged.
	/// </summary>
	public partial class PlayerInteraction
	{
		[Header("Placing")]
		[Tooltip("The pickup key places the held item where the ghost shows, instead of dropping it from the hand")]
		public bool PlaceInsteadOfDrop = true;
		[Tooltip("The steepest surface an item can be placed on, in degrees. Anything steeper counts as a wall")]
		[Range(0.0f, 89.0f)] public float MaxPlaceSlope = 40.0f;
		[Tooltip("Gap left between a placed item and whatever it's next to, in meters, so it's never touching when it lands")]
		[Min(0.0f)] public float PlaceGap = 0.01f;
		[Tooltip("The furthest an item can be moved from where it's aimed to make room for it, in meters. Further than that " +
				 "and there's nowhere to place it")]
		[Min(0.0f)] public float MaxPlaceShift = 1.0f;
		[Tooltip("How far below where it ends up an item can still find something to rest on, in meters. With nothing under " +
				 "it that close, like when pushed off the edge of a table, it can't be placed there")]
		[Min(0.0f)] public float MaxPlaceDrop = 0.3f;
		[Tooltip("The see-through look of the ghost that shows where the item will go. A plain see-through white is made if left empty")]
		public Material GhostMaterial;

		/// <summary>True while the held item has somewhere to be placed, where the ghost is showing.</summary>
		public bool CanPlaceHeldItem { get; private set; }
		public event Action<bool> OnCanPlaceChanged;

		/// <summary>Why the held item can't be placed where it's aimed right now, or where it will go. For the debug overlay.</summary>
		public string PlaceDebug { get; private set; } = "";

		private Vector3 _placePosition;
		private Quaternion _placeRotation;

		// the last spot worked out is kept while the aim stays still, and checked again a few times a second, as the search
		// for room near a wall can take a lot of physics checks
		private Vector3 _lastAimFrom, _lastAimDirection;
		private Item _lastAimItem;
		private float _lastAimTime = -1.0f;
		private bool _lastAimValid;
		private string _lastAimDebug = "";
		private const float PlaceRecheckTime = 0.2f;

		// the held item's size, from its origin in its own rotation: its visible parts and its colliders together
		private Bounds _placeBounds;

		private GameObject _ghost;
		private Item _ghostFor;
		private readonly List<Mesh> _ghostMeshes = new List<Mesh>();
		private Material _ghostMaterial;

		// a box collider far below the world, used to work out how far a spot pokes into things. it has to be switched on
		// for that to work, so it's a trigger, out of everyone's way
		private BoxCollider _probe;
		private readonly Collider[] _placeOverlaps = new Collider[32];
		private const int PlaceIterations = 8;

		/// <summary>Works out where the held item would be placed right now. Called every frame after the aim is updated.</summary>
		private void UpdatePlacement()
		{
			bool valid = false;
			PlaceDebug = HeldItem == null ? "" : !PlaceInsteadOfDrop ? "placing is off" : !PickupWouldPlace() ? "pickup puts it in / hands it over instead" : "";

			if (PlaceInsteadOfDrop && HeldItem != null && _camera != null && PickupWouldPlace())
			{
				bool still = HeldItem == _lastAimItem && Time.time - _lastAimTime < PlaceRecheckTime &&
							 (_camera.position - _lastAimFrom).sqrMagnitude < 0.0001f &&
							 Vector3.Dot(_camera.forward, _lastAimDirection) > 0.99999f;

				if (still)
				{
					valid = _lastAimValid;
					PlaceDebug = _lastAimDebug;
				}
				else
				{
					valid = FindPlacement(out _placePosition, out _placeRotation);
					if (valid) PlaceDebug = "can place at " + _placePosition.ToString("F2");
					_lastAimItem = HeldItem;
					_lastAimTime = Time.time;
					_lastAimFrom = _camera.position;
					_lastAimDirection = _camera.forward;
					_lastAimValid = valid;
					_lastAimDebug = PlaceDebug;
				}
			}
			else _lastAimItem = null;

			SetCanPlace(valid);
		}

		// the pickup key places the item, rather than handing it to a mailbox or putting it in a crate
		private bool PickupWouldPlace()
		{
			if (LookedAtReceiver != null) return false;
			return LookedAtCrate == null || !LookedAtCrate.CanStore(HeldItem);
		}

		private void SetCanPlace(bool canPlace)
		{
			if (canPlace == CanPlaceHeldItem) return;

			CanPlaceHeldItem = canPlace;
			OnCanPlaceChanged?.Invoke(canPlace);
		}

		private void ClearPlacement()
		{
			SetCanPlace(false);
			if (_ghost != null) _ghost.SetActive(false);
		}

		private void PlaceHeldItem()
		{
			Item item = HeldItem;
			if (DebugLogging) Debug.Log("PlayerInteraction: placed '" + item.name + "'.", item);

			item.PlaySound(ItemSound.Drop, HandAudio);

			// moved into place while still held, so it lets go right there, still and upright
			item.transform.SetPositionAndRotation(_placePosition, _placeRotation);
			ReleaseHeldItem(Vector3.zero);

			Rigidbody body = item.GetComponent<Rigidbody>();
			if (body != null)
			{
				body.position = _placePosition;
				body.rotation = _placeRotation;
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
			}

			SetCanPlace(false);
			_lastAimItem = null;
			if (_ghost != null) _ghost.SetActive(false);
		}

		// -------------------------------------
		// Finding the spot

		private int PlaceMask => PickupLayers & ~(1 << gameObject.layer);

		private bool FindPlacement(out Vector3 position, out Quaternion rotation)
		{
			position = default;
			rotation = Quaternion.identity;
			int mask = PlaceMask;

			if (!Physics.Raycast(_camera.position, _camera.forward, out RaycastHit hit, PickupDistance, mask, QueryTriggerInteraction.Ignore))
				return Fail("aiming at nothing within " + PickupDistance + " m");

			// walls and anything too steep can't be placed on
			float slope = Vector3.Angle(hit.normal, Vector3.up);
			if (slope > MaxPlaceSlope) return Fail("'" + hit.collider.name + "' is too steep (" + slope.ToString("0") + " degrees)");

			// upright on the surface (tilted to match a slope) and turned to face the player, then turned by the item's own
			// Place Rotation (a pistol or a note lies flat, say)
			Vector3 up = hit.normal;
			Vector3 facing = Vector3.ProjectOnPlane(_camera.position - hit.point, up);
			if (facing.sqrMagnitude < 0.0001f) facing = Vector3.ProjectOnPlane(-_camera.forward, up);
			if (facing.sqrMagnitude < 0.0001f) facing = Vector3.ProjectOnPlane(transform.forward, up);
			rotation = PlaceRotationFacing(facing.normalized, up, HeldItem);

			Vector3 extents = Vector3.Max(_placeBounds.extents, Vector3.one * 0.01f);
			Vector3 padded = extents + Vector3.one * PlaceGap;
			// how far the middle of the box is above its bottom face, along the surface's up
			float lift = HalfHeightAlong(up, rotation, padded);

			Vector3 aimed = hit.point + up * lift;
			Vector3 from = hit.point + hit.normal * 0.02f;

			// push it out of anything it pokes into: sideways out of a wall, up on top of something under it. squeezed
			// between two things (a wall and the player), pushing just bounces between them or out the far side, so
			// nearby spots are tried too
			if (!TryPlaceFrom(aimed, aimed, from, padded, rotation, mask, out Vector3 middle, out string reason) &&
				!FindNearbyRoom(aimed, from, up, padded, rotation, mask, out middle))
				return Fail(reason + " near '" + hit.collider.name + "'");

			position = middle - rotation * _placeBounds.center;
			return true;
		}

		// pushes a box starting at start clear of things, settles it, and checks it's still reachable from where the aim
		// landed. false, with the reason, if that spot doesn't work out
		private bool TryPlaceFrom(Vector3 start, Vector3 aimed, Vector3 from, Vector3 padded, Quaternion rotation, int mask, out Vector3 middle, out string reason, int passes = PlaceIterations)
		{
			middle = start;
			reason = null;
			if (!PushClear(ref middle, padded, rotation, mask, passes)) { reason = "no room"; return false; }
			if ((middle - aimed).magnitude > MaxPlaceShift) { reason = "the nearest room is past Max Place Shift"; return false; }

			// pushed off a ledge or lifted: let it settle onto what's underneath, or give up if there's nothing close
			if (!Settle(ref middle, padded, rotation, mask)) { reason = "nothing to rest on once moved to make room"; return false; }

			// never through a wall: the spot has to be in plain sight from where the ray landed
			if (Physics.Linecast(from, middle, out RaycastHit blocked, mask, QueryTriggerInteraction.Ignore) && !IsSupportUnder(blocked, middle))
			{
				reason = "the room for it is behind '" + blocked.collider.name + "'";
				return false;
			}

			return true;
		}

		private bool Fail(string reason)
		{
			PlaceDebug = reason;
			return false;
		}

		// a line from the aimed spot down to a box resting on it can clip the very thing it rests on, which is fine
		private static bool IsSupportUnder(RaycastHit blocked, Vector3 middle)
		{
			return blocked.point.y <= middle.y && Vector3.Angle(blocked.normal, Vector3.up) < 60.0f;
		}

		// moves the box out of everything it overlaps, a few times over as one push can lead into another. false if it
		// couldn't get clear
		private bool PushClear(ref Vector3 middle, Vector3 padded, Quaternion rotation, int mask, int passes = PlaceIterations)
		{
			BoxCollider probe = GetProbe();
			probe.size = padded * 2.0f;

			for (int pass = 0; pass < passes; pass++)
			{
				bool moved = false;
				int count = Physics.OverlapBoxNonAlloc(middle, padded, _placeOverlaps, rotation, mask, QueryTriggerInteraction.Ignore);

				for (int i = 0; i < count; i++)
				{
					Collider other = _placeOverlaps[i];
					if (other == null || other == probe || IsPlayerCollider(other)) continue;

					if (Physics.ComputePenetration(probe, middle, rotation, other, other.transform.position, other.transform.rotation,
						out Vector3 direction, out float distance) && distance > 0.0f)
					{
						middle += direction * (distance + 0.001f);
						moved = true;
					}
				}

				// the player's body too, so it's never placed where the player is standing
				float intoPlayer = PlayerOverlap(middle, padded, rotation);
				if (intoPlayer > 0.0f)
				{
					Vector3 away = middle - transform.TransformPoint(_controller.center);
					away.y = 0.0f;
					if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
					middle += away.normalized * (intoPlayer + 0.01f);
					moved = true;
				}

				if (!moved) return true;
			}

			return Physics.OverlapBoxNonAlloc(middle, padded, _placeOverlaps, rotation, mask, QueryTriggerInteraction.Ignore) == 0 &&
				   PlayerOverlap(middle, padded, rotation) <= 0.0f;
		}

		// tries spots around the aimed one, nearest first: to the sides (across the view), then away from and toward the
		// player, then the diagonals. each is pushed clear, settled and checked from there. the first that works wins
		private bool FindNearbyRoom(Vector3 aimed, Vector3 from, Vector3 up, Vector3 padded, Quaternion rotation, int mask, out Vector3 found)
		{
			found = aimed;
			Vector3 ahead = Vector3.ProjectOnPlane(_camera.forward, up);
			if (ahead.sqrMagnitude < 0.0001f) ahead = Vector3.ProjectOnPlane(transform.forward, up);
			ahead.Normalize();
			Vector3 side = Vector3.Cross(up, ahead).normalized;

			Vector3[] directions =
			{
				side, -side, ahead, -ahead,
				(side + ahead).normalized, (-side + ahead).normalized, (side - ahead).normalized, (-side - ahead).normalized,
			};

			// steps of a tenth of the item's width, at least 5 cm
			float step = Mathf.Max(0.05f, Mathf.Min(padded.x, padded.z) * 0.2f);

			for (float distance = step; distance <= MaxPlaceShift + 0.0001f; distance += step)
			{
				foreach (Vector3 direction in directions)
				{
					if (TryPlaceFrom(aimed + direction * distance, aimed, from, padded, rotation, mask, out Vector3 middle, out _, 3))
					{
						found = middle;
						return true;
					}
				}
			}

			return false;
		}

		// drops the box straight down onto whatever is below it. false if nothing is close enough underneath
		private bool Settle(ref Vector3 middle, Vector3 padded, Quaternion rotation, int mask)
		{
			// starting a hair higher so something it's resting right on is still found
			const float start = 0.005f;
			Vector3 from = middle + Vector3.up * start;

			if (!Physics.BoxCast(from, padded, Vector3.down, out RaycastHit below, rotation, MaxPlaceDrop + start, mask, QueryTriggerInteraction.Ignore))
				return false;

			middle = from + Vector3.down * below.distance;
			return true;
		}

		private bool IsPlayerCollider(Collider other)
		{
			for (int i = 0; i < _playerColliders.Length; i++)
			{
				if (_playerColliders[i] == other) return true;
			}
			return other is CharacterController;
		}

		// half the box's height along a direction, for a box turned by rotation
		private static float HalfHeightAlong(Vector3 direction, Quaternion rotation, Vector3 extents)
		{
			Vector3 local = Quaternion.Inverse(rotation) * direction;
			return Mathf.Abs(local.x) * extents.x + Mathf.Abs(local.y) * extents.y + Mathf.Abs(local.z) * extents.z;
		}

		private BoxCollider GetProbe()
		{
			if (_probe != null) return _probe;

			var holder = new GameObject("Place Probe");
			holder.hideFlags = HideFlags.HideInHierarchy;
			holder.layer = 2; // Ignore Raycast
			holder.transform.position = new Vector3(0.0f, -10000.0f, 0.0f);
			_probe = holder.AddComponent<BoxCollider>();
			_probe.isTrigger = true;
			return _probe;
		}

		// -------------------------------------
		// The held item's size

		/// <summary>The box around an item's visible parts and colliders together, from its origin in its own rotation.</summary>
		/// <summary>The rotation an item is placed at: upright on a surface with the given up, its front toward facing,
		/// turned by its Place Rotation. Also used by the Placement Rotation tool's preview.</summary>
		public static Quaternion PlaceRotationFacing(Vector3 facing, Vector3 up, Item item)
		{
			Quaternion upright = Quaternion.LookRotation(facing, up);
			return item != null ? upright * Quaternion.Euler(item.PlaceRotation) : upright;
		}

		/// <summary>The box placing an item works with, measured from the item's pivot along its own axes. Also used by the
		/// Placement Rotation tool's preview.</summary>
		public static Bounds PlacementBounds(Item item)
		{
			// the colliders are what it rests on once placed, so they set the box. the visual bounds are only a fallback:
			// they count hidden meshes and measure skinned ones loosely, which left a dead rat floating above the floor
			Transform root = item.transform;
			Quaternion toLocal = Quaternion.Inverse(root.rotation);
			Bounds bounds = default;
			bool found = false;

			// colliders are switched off while held, so their sizes are read from their settings instead
			foreach (Collider part in item.GetComponentsInChildren<Collider>(true))
			{
				if (part.isTrigger) continue;
				if (!LocalColliderBox(part, out Bounds local)) continue;

				Vector3 min = local.min, max = local.max;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 point = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
					Vector3 offset = toLocal * (part.transform.TransformPoint(point) - root.position);
					if (!found) { bounds = new Bounds(offset, Vector3.zero); found = true; }
					else bounds.Encapsulate(offset);
				}
			}

			return found ? bounds : item.GetVisualBounds();
		}

		// a collider's box in its own transform's space
		private static bool LocalColliderBox(Collider part, out Bounds local)
		{
			switch (part)
			{
				case BoxCollider box:
					local = new Bounds(box.center, box.size);
					return true;
				case SphereCollider sphere:
					local = new Bounds(sphere.center, Vector3.one * sphere.radius * 2.0f);
					return true;
				case CapsuleCollider capsule:
					Vector3 size = Vector3.one * capsule.radius * 2.0f;
					size[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2.0f);
					local = new Bounds(capsule.center, size);
					return true;
				case MeshCollider mesh when mesh.sharedMesh != null:
					local = mesh.sharedMesh.bounds;
					return true;
				default:
					local = default;
					return false;
			}
		}

		// -------------------------------------
		// The ghost

		/// <summary>Shows the ghost where the item will be placed, or hides it. Called every frame after the held item is moved.</summary>
		private void UpdateGhost()
		{
			// hidden while the held item is aimed at something it would be used on, like paper towels at a stain
			bool show = HeldItem != null && CanPlaceHeldItem && !IsConsuming && !HeldItem.IsAimedAtUseTarget;

			if (!show)
			{
				if (_ghost != null) _ghost.SetActive(false);
				return;
			}

			if (_ghostFor != HeldItem || _ghost == null) BuildGhost(HeldItem);

			_ghost.transform.SetPositionAndRotation(_placePosition, _placeRotation);
			_ghost.SetActive(true);
		}

		// a see-through copy of the item's meshes, with no colliders or scripts
		private void BuildGhost(Item item)
		{
			DestroyGhost();

			_ghostFor = item;
			_ghost = new GameObject("Place Ghost");
			_ghost.layer = 2; // Ignore Raycast
			_ghost.SetActive(false);

			Material material = GetGhostMaterial();
			Transform root = item.transform;
			Quaternion toLocal = Quaternion.Inverse(root.rotation);

			foreach (Renderer part in item.GetComponentsInChildren<Renderer>())
			{
				Mesh mesh = null;

				if (part is MeshRenderer)
				{
					MeshFilter filter = part.GetComponent<MeshFilter>();
					if (filter != null) mesh = filter.sharedMesh;
				}
				else if (part is SkinnedMeshRenderer skinned)
				{
					// a posed copy of a skinned mesh, like a rat. baked without the renderer's scale, which comes out at
					// its real size: with it, scale gets applied twice over or shrunk away when its parents are scaled
					// up and down (the rat's armature is scaled by 100 under a 0.065 parent)
					mesh = new Mesh();
					skinned.BakeMesh(mesh, false);
					_ghostMeshes.Add(mesh);
				}

				if (mesh == null || !part.enabled) continue;

				var copy = new GameObject(part.name);
				copy.layer = 2;
				copy.transform.SetParent(_ghost.transform, false);
				copy.transform.localPosition = toLocal * (part.transform.position - root.position);
				copy.transform.localRotation = toLocal * part.transform.rotation;
				// a baked skinned mesh already has its scale in it
				copy.transform.localScale = part is SkinnedMeshRenderer ? Vector3.one : part.transform.lossyScale;

				copy.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = copy.AddComponent<MeshRenderer>();
				Material[] materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
				for (int i = 0; i < materials.Length; i++) materials[i] = material;
				renderer.sharedMaterials = materials;
				renderer.shadowCastingMode = ShadowCastingMode.Off;
				renderer.receiveShadows = false;
				renderer.lightProbeUsage = LightProbeUsage.Off;
				renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			}
		}

		private void DestroyGhost()
		{
			if (_ghost != null) Destroy(_ghost);
			_ghost = null;
			_ghostFor = null;

			foreach (Mesh mesh in _ghostMeshes)
			{
				if (mesh != null) Destroy(mesh);
			}
			_ghostMeshes.Clear();
		}

		private Material GetGhostMaterial()
		{
			if (GhostMaterial != null) return GhostMaterial;
			if (_ghostMaterial != null) return _ghostMaterial;

			// a plain see-through white, for when none is set
			Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
			if (shader == null) shader = Shader.Find("Sprites/Default");
			_ghostMaterial = new Material(shader) { name = "Place Ghost (made at runtime)" };
			Color color = new Color(1.0f, 1.0f, 1.0f, 0.3f);
			if (_ghostMaterial.HasProperty("_BaseColor")) _ghostMaterial.SetColor("_BaseColor", color);
			if (_ghostMaterial.HasProperty("_Color")) _ghostMaterial.SetColor("_Color", color);
			if (_ghostMaterial.HasProperty("_Surface"))
			{
				_ghostMaterial.SetFloat("_Surface", 1.0f);
				_ghostMaterial.SetFloat("_Blend", 0.0f);
				_ghostMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
				_ghostMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
				_ghostMaterial.SetFloat("_ZWrite", 0.0f);
				_ghostMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				_ghostMaterial.renderQueue = (int)RenderQueue.Transparent;
			}
			return _ghostMaterial;
		}

		private void OnDestroy()
		{
			DestroyGhost();
			if (_probe != null) Destroy(_probe.gameObject);
			if (_ghostMaterial != null) Destroy(_ghostMaterial);
		}
	}
}
