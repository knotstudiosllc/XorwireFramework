using UnityEngine;
using KnotStudios.XR;

public class XWDevToolToggle : MonoBehaviour
{
    [SerializeField] private bool leftHand;
    [SerializeField] private float toggleDoubleClickThreshold = 0.3f;

    [SerializeField] private GameObject devToolObject;

    private bool _thumbstickDown;
    private int _clickCount;
    private float _lastClickTime;

    void Update()
    {
        bool down = XRInputs.ThumbstickDown(leftHand);

        if (down && !_thumbstickDown)
        {
            _thumbstickDown = true;
            RegisterClick();
        }
        else if (!down && _thumbstickDown)
        {
            _thumbstickDown = false;
        }
    }

    private void RegisterClick()
    {
        float now = Time.unscaledTime;

        if (now - _lastClickTime > toggleDoubleClickThreshold)
            _clickCount = 0;

        _clickCount++;
        _lastClickTime = now;

        int required = devToolObject.activeSelf ? 3 : 2;

        if (_clickCount >= required)
        {
            devToolObject.SetActive(!devToolObject.activeSelf);
            _clickCount = 0;
        }
    }
}