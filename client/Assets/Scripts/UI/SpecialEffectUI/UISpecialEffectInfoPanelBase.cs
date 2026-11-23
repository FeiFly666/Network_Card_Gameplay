using Common.Data;
using UnityEngine;

namespace Assets.Scripts.UI.SpecialEffectUI
{
    public abstract class UISpecialEffectInfoPanelBase : UIWindow
    {
        public abstract void ShowUp(SpecialEffectData specialEffect, Vector2 callPos, float delayTime);
    }
}
