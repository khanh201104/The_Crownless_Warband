using UnityEngine;

namespace CrownlessWarband.Presentation.UI
{
    /// <summary>
    /// Cuộn ngang bằng con lăn chuột cho dải icon mini (Di vật...) khi số lượng vượt khung hiển thị.
    /// Gắn lên viewport (có RectMask2D); Content là RectTransform chứa icon, neo trái (pivot x = 0).
    /// Chỉ cuộn khi chuột đang nằm trong viewport.
    /// </summary>
    public sealed class UiWheelScroller : MonoBehaviour
    {
        public RectTransform Viewport;
        public RectTransform Content;
        public float StepPixels = 46f;

        private void Update()
        {
            if (Viewport == null || Content == null) return;

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Approximately(wheel, 0f))
            {
                return;
            }

            if (!RectTransformUtility.RectangleContainsScreenPoint(Viewport, Input.mousePosition, null))
            {
                return;
            }

            float max = MaxScroll();
            if (max <= 0f) return;

            Vector2 pos = Content.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x + wheel * StepPixels, -max, 0f);
            Content.anchoredPosition = pos;
        }

        /// <summary>Đặt chiều dài nội dung (px) và kẹp lại vị trí cuộn.</summary>
        public void SetContentLength(float length)
        {
            if (Content == null) return;
            Vector2 sd = Content.sizeDelta;
            sd.x = length;
            Content.sizeDelta = sd;
            ClampToBounds();
        }

        public void ResetScroll()
        {
            if (Content == null) return;
            Content.anchoredPosition = new Vector2(0f, Content.anchoredPosition.y);
        }

        public void ClampToBounds()
        {
            if (Content == null) return;
            float max = MaxScroll();
            Vector2 pos = Content.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x, -max, 0f);
            Content.anchoredPosition = pos;
        }

        private float MaxScroll()
        {
            return Mathf.Max(0f, Content.rect.width - Viewport.rect.width);
        }
    }
}
