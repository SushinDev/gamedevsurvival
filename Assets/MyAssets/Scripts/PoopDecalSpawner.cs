using System.Collections.Generic;
using UnityEngine;

namespace StarterAssets
{
	/// <summary>
	/// Put this on the poop prefab (it needs a Collider and a Rigidbody). When the poop touches a surface it
	/// places a decal at the contact point, with its Y axis pointing away from the surface, as long as there
	/// aren't already too many decals overlapping that spot. While it rolls or slides along a surface it keeps
	/// leaving decals every TrailSpacing meters. Existing decals the poop lands on are spun a little.
	/// The decal list is shared between every poop, so the limits keep working after the poop objects are gone.
	/// </summary>
	public class PoopDecalSpawner : MonoBehaviour
	{
		[Header("Decal")]
		[Tooltip("The poop decal prefab that gets spawned where the poop lands")]
		public GameObject DecalPrefab;
		[Tooltip("Optional. Each decal gets one of these materials at random, for variety. Leave empty to use the prefab's own")]
		public Material[] RandomMaterials = new Material[0];
		[Tooltip("How far the decal's origin is pushed into the surface, against the surface normal. 0 puts the origin exactly on the surface")]
		public float SurfaceInset = 0.0f;
		[Tooltip("Spin each decal by a random amount around the surface normal so they don't all look the same")]
		public bool RandomizeRotation = true;
		[Tooltip("Only surfaces on these layers get a decal. Leave out the Player layer so the poop doesn't decal the player")]
		public LayerMask SurfaceLayers = ~0;

		[Header("Trail")]
		[Tooltip("Also leave decals behind while the poop is rolling or sliding along a surface, not just when it lands")]
		public bool LeaveTrail = true;
		[Tooltip("How far the poop has to move along a surface before it leaves another decal. Keep this at or above Overlap Radius, or the overlap limit will block most of them")]
		public float TrailSpacing = 0.5f;

		[Header("Limits")]
		[Tooltip("Existing decals within this distance of a hit count as overlapping it")]
		public float OverlapRadius = 0.4f;
		[Tooltip("A new decal is only created if fewer than this many existing decals overlap the hit point. Existing decals are never removed because of overlap")]
		public int MaxOverlappingDecals = 2;
		[Tooltip("Most poop decals allowed in the scene at once. When this is passed the oldest one is removed. Set to 0 for no limit")]
		public int MaxTotalDecals = 100;

		[Header("Overlap Movement")]
		[Tooltip("Degrees that existing decals spin in place each time a poop lands on them. Negative spins the other way, 0 turns it off")]
		public float OverlapRotationAmount = 20.0f;

		// shared by every poop, so the limits count all poop decals and not just this poop's
		private static readonly List<GameObject> _decals = new List<GameObject>();
		private static readonly List<Transform> _overlappedDecals = new List<Transform>();

		// where this poop last tried to leave a decal, used to space out the trail
		private Vector3 _lastDecalPoint;
		private bool _hasLastDecalPoint;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			// keeps the list clean when entering play mode without a domain reload
			_decals.Clear();
			_overlappedDecals.Clear();
		}

		private float _quietUntil = -1.0f;

		/// <summary>
		/// Leaves no decals for a while, and none for resting where it is now. Used when a saved poop is put back on load,
		/// as its old stain is put back too.
		/// </summary>
		public void StayQuietFor(float seconds)
		{
			_quietUntil = Time.time + seconds;
			_lastDecalPoint = transform.position;
			_hasLastDecalPoint = true;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (Time.time < _quietUntil) return;
			if (DecalPrefab == null || !IsDecalSurface(collision)) return;

			PlaceDecalAt(collision.GetContact(0));
		}

		private void OnCollisionStay(Collision collision)
		{
			if (Time.time < _quietUntil) return;
			if (!LeaveTrail || DecalPrefab == null || !IsDecalSurface(collision)) return;

			ContactPoint contact = collision.GetContact(0);

			// only leave another decal once the poop has moved far enough from the last one,
			// so a poop sitting still leaves nothing and a rolling one leaves a decal every TrailSpacing
			if (_hasLastDecalPoint && (contact.point - _lastDecalPoint).sqrMagnitude < TrailSpacing * TrailSpacing) return;

			PlaceDecalAt(contact);
		}

		private bool IsDecalSurface(Collision collision)
		{
			// ignore anything that isn't on a layer that should get decals
			return (SurfaceLayers.value & (1 << collision.gameObject.layer)) != 0;
		}

		private void PlaceDecalAt(ContactPoint contact)
		{
			// only fixed surfaces get decals, not things that can move (items, other poops) or the player
			if (!DecalAnchor.IsStaticSurface(contact.otherCollider)) return;

			_lastDecalPoint = contact.point;
			_hasLastDecalPoint = true;

			// the contact normal points away from the surface that was hit
			TryPlaceDecal(contact.point, contact.normal, contact.otherCollider);
		}

		private void TryPlaceDecal(Vector3 point, Vector3 normal, Collider surface)
		{
			// hitting an edge gives a normal halfway between two faces, which would leave the splat tilted through the corner
			// where it can't be cleaned. no splat there: it'll make one when it lands properly
			if (!DecalAnchor.OnFace(surface, point, ref normal)) return;

			// forget about any decals that have been destroyed by something else
			_decals.RemoveAll(decal => decal == null);

			// find the existing decals that overlap this hit
			float sqrRadius = OverlapRadius * OverlapRadius;
			_overlappedDecals.Clear();

			for (int i = 0; i < _decals.Count; i++)
			{
				if ((_decals[i].transform.position - point).sqrMagnitude <= sqrRadius)
				{
					_overlappedDecals.Add(_decals[i].transform);
				}
			}

			// spin the decals that were landed on. The decal's Y axis is the surface normal, so they swirl in place
			for (int i = 0; i < _overlappedDecals.Count; i++)
			{
				_overlappedDecals[i].Rotate(0.0f, OverlapRotationAmount, 0.0f, Space.Self);
			}

			// if enough decals already cover this spot, don't add another
			if (_overlappedDecals.Count >= MaxOverlappingDecals) return;

			// point the decal's Y axis away from the surface, along the surface normal
			Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal);

			if (RandomizeRotation)
			{
				// spin around the decal's own Y axis, which is the surface normal
				rotation *= Quaternion.Euler(0.0f, Random.Range(0.0f, 360.0f), 0.0f);
			}

			GameObject decal = Instantiate(DecalPrefab, point - normal * SurfaceInset, rotation);
			DecalAnchor.PickMaterial(decal, RandomMaterials);
			DecalAnchor.Attach(decal, surface, normal);
			_decals.Add(decal);

			// over the total limit, so remove the oldest decal
			if (MaxTotalDecals > 0 && _decals.Count > MaxTotalDecals)
			{
				Destroy(_decals[0]);
				_decals.RemoveAt(0);
			}
		}
	}
}