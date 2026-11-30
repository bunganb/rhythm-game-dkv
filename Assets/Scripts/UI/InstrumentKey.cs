using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GamelanRhythm
{
    public sealed class InstrumentKey : MonoBehaviour, IPointerDownHandler, ICanvasRaycastFilter
    {
        static readonly System.Collections.Generic.List<InstrumentKey> ActiveKeys =
            new System.Collections.Generic.List<InstrumentKey>();
        [SerializeField] GamelanGame game;
        [SerializeField] int playerId, noteIndex;
        [SerializeField] Image face;
        [SerializeField] Color baseColor;
        Vector3 baseScale;
        Coroutine pressRoutine;

        void OnEnable()
        {
            if (!ActiveKeys.Contains(this)) ActiveKeys.Add(this);
        }

        void OnDisable()
        {
            ActiveKeys.Remove(this);
        }

        public void Initialize(GamelanGame owner, int player, int key, Image visual)
        {
            game = owner;
            playerId = player;
            noteIndex = key;
            face = visual;
            baseColor = visual.color;
            baseScale = visual.rectTransform.localScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (pressRoutine != null) StopCoroutine(pressRoutine);
            pressRoutine = StartCoroutine(Animate());
            game.Press(playerId, noteIndex);
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            var ownRect = transform as RectTransform;
            if (ownRect == null) return true;
            if (!ContainsTouchBounds(ownRect, screenPoint, eventCamera)) return false;
            Vector2 ownCenter = RectTransformUtility.WorldToScreenPoint(eventCamera, ownRect.position);
            float ownDistance = (screenPoint - ownCenter).sqrMagnitude;

            for (int i = 0; i < ActiveKeys.Count; i++)
            {
                var other = ActiveKeys[i];
                if (other == null || other == this || !other.isActiveAndEnabled) continue;
                var otherRect = other.transform as RectTransform;
                if (otherRect == null || !ContainsTouchBounds(otherRect, screenPoint, eventCamera)) continue;

                Vector2 otherCenter = RectTransformUtility.WorldToScreenPoint(eventCamera, otherRect.position);
                float otherDistance = (screenPoint - otherCenter).sqrMagnitude;
                if (otherDistance + 0.01f < ownDistance) return false;
            }

            return true;
        }

        static bool ContainsTouchBounds(RectTransform rect, Vector2 screenPoint, Camera eventCamera)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rect, screenPoint, eventCamera, out Vector2 localPoint)) return false;

            // Keep touch bounds inside wide neighboring key sprites while leaving the art unchanged.
            Rect bounds = rect.rect;
            return Mathf.Abs(localPoint.x) <= bounds.width * 0.325f &&
                   Mathf.Abs(localPoint.y) <= bounds.height * 0.45f;
        }

        IEnumerator Animate()
        {
            face.rectTransform.localScale = Vector3.Scale(baseScale, new Vector3(1.12f, 0.85f, 1));
            face.color = Color.white;
            yield return new WaitForSecondsRealtime(0.06f);
            face.rectTransform.localScale = Vector3.Scale(baseScale, new Vector3(0.95f, 1.08f, 1));
            yield return new WaitForSecondsRealtime(0.06f);
            face.rectTransform.localScale = baseScale;
            face.color = baseColor;
            pressRoutine = null;
        }
    }
}
