using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace neunOrchid.udonAtmos.Runtime
{
    public enum DramaTriggerKey
    {
        None = 0,
        Use = 1,
        Grab = 2,
        Drop = 3,
        Jump = 4
    }

    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonAtmosEasterEggNote : UdonSharpBehaviour
    {
        [Header("Menu / Note Target")]
        public GameObject noteRoot;
        public Vector3 hudOffset = new Vector3(0.24f, -0.14f, 0.85f);
        public float followLerp = 14f;
        public float autoHideSeconds = 8f;

        [Header("Trigger Config")]
        public DramaTriggerKey triggerKey = DramaTriggerKey.Use;
        public bool requireDesktopOnly = false;
        public bool onlyWhenNotInVrMenuHint = true;

        [Header("Optional Copy")]
        public string creatorTag = "neunOrchid";
        public string noteLine = "udonAtmos · 24h wind, soft damping, zero pop.";

        private bool _isOpen = false;
        private float _hideTimer = 0f;

        private void Start()
        {
            SetNoteOpen(false);
        }

        public override void Interact()
        {
            ToggleNote();
        }

        public override void InputUse(bool value, UdonInputEventArgs args)
        {
            if (value && triggerKey == DramaTriggerKey.Use)
                TryToggleByKey();
        }

        public override void InputGrab(bool value, UdonInputEventArgs args)
        {
            if (value && triggerKey == DramaTriggerKey.Grab)
                TryToggleByKey();
        }

        public override void InputDrop(bool value, UdonInputEventArgs args)
        {
            if (value && triggerKey == DramaTriggerKey.Drop)
                TryToggleByKey();
        }

        public override void InputJump(bool value, UdonInputEventArgs args)
        {
            if (value && triggerKey == DramaTriggerKey.Jump)
                TryToggleByKey();
        }

        private void TryToggleByKey()
        {
            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (localPlayer == null || !localPlayer.IsValid()) return;
            if (requireDesktopOnly && localPlayer.IsUserInVR()) return;
            ToggleNote();
        }

        public void ToggleNote()
        {
            SetNoteOpen(!_isOpen);
        }

        public void OpenNote()
        {
            SetNoteOpen(true);
        }

        public void CloseNote()
        {
            SetNoteOpen(false);
        }

        private void SetNoteOpen(bool open)
        {
            _isOpen = open;
            _hideTimer = open ? Mathf.Max(0f, autoHideSeconds) : 0f;
            if (noteRoot != null) noteRoot.SetActive(open);
        }

        private void LateUpdate()
        {
            if (!_isOpen || noteRoot == null) return;

            VRCPlayerApi localPlayer = Networking.LocalPlayer;
            if (localPlayer == null || !localPlayer.IsValid()) return;

            VRCPlayerApi.TrackingData head = localPlayer.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion headRot = head.rotation;
            Vector3 targetPos = head.position + headRot * hudOffset;
            Quaternion targetRot = Quaternion.LookRotation(noteRoot.transform.position - head.position, Vector3.up);

            float t = 1f - Mathf.Exp(-Mathf.Max(1f, followLerp) * Time.deltaTime);
            noteRoot.transform.position = Vector3.Lerp(noteRoot.transform.position, targetPos, t);
            noteRoot.transform.rotation = Quaternion.Slerp(noteRoot.transform.rotation, targetRot, t);

            if (autoHideSeconds > 0f)
            {
                _hideTimer -= Time.deltaTime;
                if (_hideTimer <= 0f) SetNoteOpen(false);
            }
        }
    }
}