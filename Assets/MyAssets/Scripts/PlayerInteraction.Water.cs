using System;
using UnityEngine;

namespace StarterAssets
{
	/// <summary>
	/// Drinking from water like the sink: with empty hands, aim at it and hold the use button. See DrinkableWater.
	/// </summary>
	public partial class PlayerInteraction
	{
		/// <summary>Water being looked at that could be drunk from, or null. Only while the hands are empty.</summary>
		public DrinkableWater LookedAtWater { get; private set; }
		public event Action<DrinkableWater> OnLookedAtWaterChanged;

		/// <summary>True while the player is holding the use button to drink from the water.</summary>
		public bool IsDrinkingWater { get; private set; }

		private Vector3 _waterPoint;

		// called every frame after the aim is updated. a fresh press starts drinking, like with a drink in hand
		private void UpdateWaterDrinking(bool usePressed)
		{
			SetLookedAtWater(FindWater());

			if (LookedAtWater == null) return;

			if (usePressed) IsDrinkingWater = true;
			else if (IsDrinkingWater && !IsUseHeld()) IsDrinkingWater = false;

			if (IsDrinkingWater)
			{
				LookedAtWater.DrinkFor(_stats, Time.deltaTime * _stats.DrinkSpeed);
				LookedAtWater.SplashAt(_waterPoint);
			}
			else LookedAtWater.StopSplash();
		}

		// the water in the middle of the view, if nothing solid is in the way and there's nothing else there to act on
		private DrinkableWater FindWater()
		{
			if (HeldItem != null || LookedAtItem != null || LookedAtCrate != null || LookedAtInteractable != null) return null;

			Ray ray = new Ray(_camera.position, _camera.forward);
			foreach (DrinkableWater water in DrinkableWater.All)
			{
				if (!water.TryHit(ray, PickupDistance, out float distance)) continue;
				if (Physics.Raycast(ray, distance - 0.01f, PickupLayers & ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)) continue;

				_waterPoint = ray.GetPoint(distance);
				return water;
			}
			return null;
		}

		private void SetLookedAtWater(DrinkableWater water)
		{
			if (water == LookedAtWater) return;

			if (LookedAtWater != null) LookedAtWater.StopSplash();
			IsDrinkingWater = false;
			LookedAtWater = water;
			OnLookedAtWaterChanged?.Invoke(water);
		}

		private void ClearWater() => SetLookedAtWater(null);

		// the drink's own drinking loop
		private void PlayWaterSound()
		{
			Item drink = LookedAtWater != null ? LookedAtWater.Drink : null;
			SoundEvent loop = drink != null ? drink.FindOrReport(ItemSound.Consuming) : null;
			if (loop != null) SoundManager.StartLoop(MouthAudio, loop, drink, "Item Sounds > Consuming");
		}
	}
}
