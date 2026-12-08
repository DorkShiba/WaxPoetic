using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.UI;
using TMPro;
using Interfaces;
using Systems;
using UnityEngine;

namespace UI
{
    internal enum GaugeUINames
    {
        HPBarFrame,
        StaminaBarFrame,
        EXPBarFrame,
    }

    public class MainHUD : BaseUI
    {
        [SerializeField] private GaugeUI _HPBar, _StaminaBar, _EXPBar;

        void Start()
        {
            Init();
        }

        public override void Init()
        {
            Bind<GaugeUI>(typeof(GaugeUINames));
            _HPBar = Get<GaugeUI>((int)GaugeUINames.HPBarFrame);
            _StaminaBar = Get<GaugeUI>((int)GaugeUINames.StaminaBarFrame);
            _EXPBar = Get<GaugeUI>((int)GaugeUINames.EXPBarFrame);

            _HPBar.Init();
            _StaminaBar.Init();
            _EXPBar.Init();

            Managers.Player.OnHealthChanged -= UpdateHP;
            Managers.Player.OnHealthChanged += UpdateHP;
            Managers.Player.OnStaminaChanged -= UpdateStamina;
            Managers.Player.OnStaminaChanged += UpdateStamina;
        }

        private void UpdateHP(float current, float max)
        {
            string text = $"{current} / {max}";
            _HPBar.SetValue(current, max);
            _HPBar.SetText(text);
        }

        private void UpdateStamina(float current, float max)
        {
            string text = $"{current} / {max}";
            _StaminaBar.SetValue(current, max);
            _StaminaBar.SetText(text);
        }

        private void UpdateEXP(float current, float max)
        {
            float ratio = current / max;
            string text = $"EXP {ratio:P2}";
            _EXPBar.SetValue(current, max);
            _EXPBar.SetText(text);
        }
    }
}
