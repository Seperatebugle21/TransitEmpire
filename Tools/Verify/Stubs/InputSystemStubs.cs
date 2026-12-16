// Signature stubs for com.unity.inputsystem, restricted to the members used.
#pragma warning disable
using UnityEngine.EventSystems;

namespace UnityEngine.InputSystem
{
    public enum TouchPhase { None, Began, Moved, Ended, Canceled, Stationary }
    public abstract class InputControl { }
    public abstract class InputControl<TValue> : InputControl where TValue : struct { public TValue ReadValue() => default; }
    public class Vector2Control : InputControl<Vector2> { }
    public class ButtonControl : InputControl<float>
    {
        public bool isPressed => false;
        public bool wasPressedThisFrame => false;
        public bool wasReleasedThisFrame => false;
    }
    public class KeyControl : ButtonControl { }
    public class InputDevice : InputControl { }
    public class Pointer : InputDevice { public Vector2Control position => null; }
    public class Mouse : Pointer
    {
        public static Mouse current => null;
        public Vector2Control scroll => null;
        public ButtonControl leftButton => null;
    }
    public class Keyboard : InputDevice
    {
        public static Keyboard current => null;
        public KeyControl escapeKey => null;
    }
    namespace Utilities
    {
        public struct ReadOnlyArray<TValue>
        {
            public int Count => 0;
            public TValue this[int index] => default;
        }
    }
    namespace EnhancedTouch
    {
        public static class EnhancedTouchSupport
        {
            public static bool enabled => false;
            public static void Enable() { }
            public static void Disable() { }
        }
        public struct Touch
        {
            public static Utilities.ReadOnlyArray<Touch> activeTouches => default;
            public TouchPhase phase => default;
            public Vector2 screenPosition => default;
        }
    }
    namespace UI
    {
        public class InputSystemUIInputModule : BaseInputModule { }
    }
}
