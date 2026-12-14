using UnityEngine;
using UnityEngine.XR;

// Sample once before each chapter reads its UI or gameplay actions.
public sealed class ChapterVRButtons
{
    struct Hand
    {
        InputDevice device;
        int previous, armed;
        public int pressed, held;

        public void Read(InputDevice current)
        {
            int down = 0;
            if (current.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary) && primary) down |= 1;
            if (current.TryGetFeatureValue(CommonUsages.secondaryButton, out bool secondary) && secondary) down |= 2;
            if (!current.isValid || current != device) armed = 0;
            // A hand connected with a button down must release it before using it.
            armed |= ~down & 3;
            pressed = down & ~previous & armed;
            held = down & armed;
            previous = down;
            device = current;
        }
    }

    Hand left, right;
    float skipAt;
    public bool XPressed => (left.pressed & 1) != 0;
    public bool XHeld => (left.held & 1) != 0;
    public bool APressed => (right.pressed & 1) != 0;
    public bool AHeld => (right.held & 1) != 0;
    public bool BPressed => (right.pressed & 2) != 0;
    public bool YPressed => (left.pressed & 2) != 0;
    public bool SkipHeldLongEnough { get; private set; }

    public void Read(bool focused, InputDevice leftHand, InputDevice rightHand, bool pauseControls=false)
    {
        if (!pauseControls && ChapterExitMenu.BlocksInput) focused=false;
        left.Read(focused ? leftHand : default);
        right.Read(focused ? rightHand : default);
        SkipHeldLongEnough = false;
        if ((left.held & 2) == 0) skipAt = 0;
        else if (YPressed) skipAt = Time.unscaledTime + 1.25f;
        else if (skipAt > 0 && Time.unscaledTime >= skipAt)
        {
            SkipHeldLongEnough = true;
            skipAt = 0;
        }
    }
}
