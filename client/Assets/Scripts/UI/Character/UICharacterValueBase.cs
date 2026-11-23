using Assets.Scripts.Model;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.UI.Characters
{
    public abstract class UICharacterValueBase : MonoBehaviour
    {
        public abstract void SetOwner(BattleCharacter owner);
        public abstract void ClearOwner();
    }

}

