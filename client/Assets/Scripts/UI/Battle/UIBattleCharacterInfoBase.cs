using Assets.Scripts.Model;
using System.Collections;
using UnityEngine;

namespace Assets.Scripts.UI.Battle
{
    public abstract class UIBattleCharacterInfoBase : UIWindow
    {
        public abstract void OnPointerInNewCharacter(BattleCharacter character);

    }
}