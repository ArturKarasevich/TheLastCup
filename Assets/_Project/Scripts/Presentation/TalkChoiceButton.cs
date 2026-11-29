using System;
using TheLastCup.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TheLastCup.Presentation
{
    [RequireComponent(typeof(Collider))]
    public class TalkChoiceButton : MonoBehaviour, IClickable
    {
        [SerializeField] private TMP_Text _buttonText;
        [SerializeField] private OutlineEffect _outline;
        [SerializeField] private Image _background;
        [SerializeField] private Image _border;

        [Header("Style Colors")]
        [SerializeField] private Color _normalBgColor = new Color(0.094f, 0.071f, 0.055f, 210f / 255f);
        [SerializeField] private Color _hoverBgColor = new Color(0.176f, 0.125f, 0.086f, 242f / 255f);
        [SerializeField] private Color _normalBorderColor = new Color(0.549f, 0.416f, 0.243f, 217f / 255f);
        [SerializeField] private Color _hoverBorderColor = new Color(0.949f, 0.757f, 0.353f, 1f);
        [SerializeField] private Color _normalTextColor = new Color(0.847f, 0.780f, 0.659f, 1f);
        [SerializeField] private Color _hoverTextColor = new Color(1f, 0.969f, 0.902f, 1f);
        [SerializeField] private float _hoverScale = 1.03f;

        private Action _onClickAction;
        private Vector3 _baseScale = Vector3.one;
        private Color _activeNormalBorder;
        private Color _activeNormalText;

        private void Awake()
        {
            if (!_outline)
                _outline = GetComponent<OutlineEffect>();

            _baseScale = transform.localScale;
            _activeNormalBorder = _normalBorderColor;
            _activeNormalText = _normalTextColor;
        }

        public void Setup(string text, Action onClick, Color? customBorderColor = null, Color? customTextColor = null)
        {
            _activeNormalBorder = customBorderColor ?? _normalBorderColor;
            _activeNormalText = customTextColor ?? _normalTextColor;

            if (_buttonText)
            {
                string trimmed = text ?? string.Empty;
                if (!trimmed.Contains("»"))
                    trimmed = "<color=#D9A441>»</color> " + trimmed;
                _buttonText.text = trimmed;
            }

            _onClickAction = onClick;
            ApplyVisualState(false);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _onClickAction = null;
            ApplyVisualState(false);
            if (_outline)
                _outline.SetLit(false);
            gameObject.SetActive(false);
        }

        public void OnHoverStart()
        {
            ApplyVisualState(true);
            if (_outline)
                _outline.SetLit(true);
        }

        public void OnHoverEnd()
        {
            ApplyVisualState(false);
            if (_outline)
                _outline.SetLit(false);
        }

        public void OnClick()
        {
            ApplyVisualState(false);
            if (_outline)
                _outline.SetLit(false);

            if (_onClickAction != null)
                _onClickAction.Invoke();
        }

        private void ApplyVisualState(bool hovered)
        {
            if (_background)
                _background.color = hovered ? _hoverBgColor : _normalBgColor;
            if (_border)
                _border.color = hovered ? _hoverBorderColor : _activeNormalBorder;
            if (_buttonText)
                _buttonText.color = hovered ? _hoverTextColor : _activeNormalText;

            transform.localScale = hovered ? _baseScale * _hoverScale : _baseScale;
        }
    }
}
