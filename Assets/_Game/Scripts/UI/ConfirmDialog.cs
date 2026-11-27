using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CucumberClicker.UI
{
    /// <summary>Modal yes/no popup. The root object is the full-screen dimmer.</summary>
    public class ConfirmDialog : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI message;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TextMeshProUGUI confirmLabel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private TextMeshProUGUI cancelLabel;

        public bool IsOpen => gameObject.activeSelf;

        private Color? confirmColor; // The scene's colour (red, for Quit/Reset/Rebirth).

        public void Show(string text, string confirmText, string cancelText, Action onConfirm)
        {
            if (confirmColor == null) confirmColor = confirmButton.targetGraphic.color;
            confirmButton.targetGraphic.color = confirmColor.Value;
            message.text = text;
            // Long messages (e.g. the rebirth summary) shrink to fit instead of overflowing.
            message.enableAutoSizing = true;
            message.fontSizeMax = Mathf.Max(message.fontSizeMax, 48);
            message.fontSizeMin = 24;
            confirmLabel.text = confirmText;
            cancelLabel.text = cancelText;

            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(() =>
            {
                Close();
                onConfirm?.Invoke();
            });
            cancelButton.onClick.RemoveAllListeners();
            cancelButton.onClick.AddListener(Close);
            cancelButton.gameObject.SetActive(true);

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        /// <summary>A message with a single button that just closes it.</summary>
        public void ShowMessage(string text, string okText)
        {
            Show(text, okText, "", null);
            cancelButton.gameObject.SetActive(false);
            confirmButton.targetGraphic.color = UIStyle.Affordable; // Good news, not a warning.
        }

        public void Close() => gameObject.SetActive(false);
    }
}
