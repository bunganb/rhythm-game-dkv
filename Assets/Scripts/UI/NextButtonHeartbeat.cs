using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GamelanRhythm
{
    [DisallowMultipleComponent]
    public sealed class NextButtonHeartbeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField, Min(1f)] float pulseScale = 1.07f;
        [SerializeField, Min(0.1f)] float pulseDuration = 0.8f;
        [SerializeField, Min(0f)] float activationDelay = 0.55f;

        RectTransform rect;
        Button button;
        CanvasGroup[] canvasGroups;
        Vector3 baseScale;
        float resumePulseAt;
        float pulseStartedAt;
        bool pointerHeld;
        bool isPulsing;

        void Awake()
        {
            rect = transform as RectTransform;
            button = GetComponent<Button>();
            canvasGroups = GetComponentsInParent<CanvasGroup>(true);
        }

        void OnEnable()
        {
            if (rect == null) rect = transform as RectTransform;
            if (button == null) button = GetComponent<Button>();
            baseScale = rect != null ? rect.localScale : Vector3.one;
            resumePulseAt = Time.unscaledTime + activationDelay;
            pointerHeld = false;
            isPulsing = false;
        }

        void LateUpdate()
        {
            if (rect == null || button == null) return;

            bool canPulse = button.isActiveAndEnabled && button.interactable &&
                !pointerHeld && Time.unscaledTime >= resumePulseAt && IsCanvasInteractable();

            if (!canPulse)
            {
                if (isPulsing)
                {
                    rect.localScale = baseScale;
                    isPulsing = false;
                }
                return;
            }

            if (!isPulsing)
            {
                baseScale = rect.localScale;
                pulseStartedAt = Time.unscaledTime;
                isPulsing = true;
            }

            float phase = (Time.unscaledTime - pulseStartedAt) / Mathf.Max(0.1f, pulseDuration);
            float pulse = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
            rect.localScale = baseScale * Mathf.Lerp(1f, pulseScale, pulse);
        }

        bool IsCanvasInteractable()
        {
            if (canvasGroups == null) return true;
            foreach (var group in canvasGroups)
                if (group != null && (!group.isActiveAndEnabled || !group.interactable || group.alpha <= 0.01f))
                    return false;
            return true;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pointerHeld = true;
            StopPulse();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pointerHeld = false;
            resumePulseAt = Time.unscaledTime + 0.3f;
        }

        void OnDisable() => StopPulse();

        void StopPulse()
        {
            if (isPulsing && rect != null) rect.localScale = baseScale;
            isPulsing = false;
        }

        public static void AttachToAllNextButtons()
        {
            foreach (var candidate in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate == null || candidate.name.IndexOf("next", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (candidate.GetComponent<NextButtonHeartbeat>() == null)
                    candidate.gameObject.AddComponent<NextButtonHeartbeat>();
            }
        }
    }
}
