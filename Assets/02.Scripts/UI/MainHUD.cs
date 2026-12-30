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
        private enum TextNames { LevelText }

        private TMP_Text _levelText;
        [SerializeField] private GaugeUI _HPBar, _StaminaBar, _EXPBar;
        private Domain.Player.PlayerController _player;

        void Start()
        {
            Init();
        }

        public override void Init()
        {
            Bind<TMP_Text>(typeof(TextNames));
            _levelText = Get<TMP_Text>((int)TextNames.LevelText);
            Bind<GaugeUI>(typeof(GaugeUINames));
            _HPBar = Get<GaugeUI>((int)GaugeUINames.HPBarFrame);
            _StaminaBar = Get<GaugeUI>((int)GaugeUINames.StaminaBarFrame);
            _EXPBar = Get<GaugeUI>((int)GaugeUINames.EXPBarFrame);

            _HPBar.Init();
            _StaminaBar.Init();
            _EXPBar.Init();

            Unsubscribe();
            _player = Managers.Player;
            if (_player == null) return;
            _player.OnHealthChanged += UpdateHP;
            _player.OnStaminaChanged += UpdateStamina;
            _player.OnExpChanged += UpdateEXP;
            UpdateEXP(_player.CurrentExp, _player.RequiredExp);
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (_player == null) return;
            _player.OnHealthChanged -= UpdateHP;
            _player.OnStaminaChanged -= UpdateStamina;
            _player.OnExpChanged -= UpdateEXP;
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
            if (_levelText != null)
                _levelText.SetText("Lv {0}", _player.CurrentLevel);

            if (max <= 0)
            {
                _EXPBar.SetValue(max == 0 ? 1 : 0, 1);
                _EXPBar.SetText(max == 0 ? "EXP MAX" : "EXP --");
                return;
            }
            float ratio = current / max;
            string text = $"EXP {ratio:P1}";
            _EXPBar.SetValue(current, max);
            _EXPBar.SetText(text);
        }
    }
}
