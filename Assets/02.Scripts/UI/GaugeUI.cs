using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.UI;
using TMPro;
using UnityEngine;

namespace UI
{
    public class GaugeUI : BaseUI
    {
        [SerializeField] private TMP_Text _valueText;
        [SerializeField] private Slider slider;

        public override void Init()
        {
            slider = gameObject.GetComponent<Slider>();
            _valueText = gameObject.GetComponentInChildren<TMP_Text>();
        }

        public void SetValue(float current, float max)
        {
            slider.value = current / max;
        }

        public void SetText(string text)
        {
            _valueText.text = text;
        }
    }
}
