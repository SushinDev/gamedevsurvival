using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	public class StarterAssetsInputs : MonoBehaviour
	{
		[Header("Character Input Values")]
		public Vector2 move;
		public Vector2 look;
		public bool jump;
		public bool sprint;
		public bool pee;
		public bool poop;
		public bool pickup;
		public bool use;
		public bool throwItem;

		[Header("Movement Settings")]
		public bool analogMovement;
		public bool lookFromTouch;

        [Header("Mouse Cursor Settings")]
		public bool cursorLocked = true;
		public bool cursorInputForLook = true;

		/// <summary>Turns looking up and down the other way. Set by the game's settings.</summary>
		public static bool InvertY;

#if ENABLE_INPUT_SYSTEM
		public void OnMove(InputValue value)
		{
			MoveInput(value.Get<Vector2>());
		}

		public void OnLook(InputValue value)
		{
			if(cursorInputForLook)
			{
				lookFromTouch = false;
				LookInput(value.Get<Vector2>());
			}
		}

		public void OnJump(InputValue value)
		{
			JumpInput(value.isPressed);
		}

		public void OnSprint(InputValue value)
		{
			SprintInput(value.isPressed);
		}

		public void OnPee(InputValue value)
		{
			PeeInput(value.isPressed);
		}

		public void OnPoop(InputValue value)
		{
			PoopInput(value.isPressed);
		}

		// Pickup, Use and Throw are one-shot: they are set to true when the button is pressed and cleared by
		// PlayerInteraction after it reads them. Releases are ignored, so these never get stuck on true
		// even if the Input System doesn't send a "released" message for the action.
		public void OnPickup(InputValue value)
		{
			if (value.isPressed) PickupInput(true);
		}

		public void OnUse(InputValue value)
		{
			if (value.isPressed) UseInput(true);
		}

		public void OnThrow(InputValue value)
		{
			if (value.isPressed) ThrowInput(true);
		}
#endif


		public void MoveInput(Vector2 newMoveDirection)
		{
			move = newMoveDirection;
		} 

		public void LookInput(Vector2 newLookDirection)
		{
			if (InvertY) newLookDirection.y = -newLookDirection.y;
			look = newLookDirection;
		}

		public void JumpInput(bool newJumpState)
		{
			jump = newJumpState;
		}

		public void SprintInput(bool newSprintState)
		{
			sprint = newSprintState;
		}

		public void PeeInput(bool newPeeState)
		{
			pee = newPeeState;
		}

		public void PoopInput(bool newPoopState)
		{
			poop = newPoopState;
		}

		public void PickupInput(bool newPickupState)
		{
			pickup = newPickupState;
		}

		public void UseInput(bool newUseState)
		{
			use = newUseState;
		}

		public void ThrowInput(bool newThrowState)
		{
			throwItem = newThrowState;
		}
		
		private void OnApplicationFocus(bool hasFocus)
		{
			SetCursorState(cursorLocked);
		}

		private void SetCursorState(bool newState)
		{
			Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
		}
	}
	
}