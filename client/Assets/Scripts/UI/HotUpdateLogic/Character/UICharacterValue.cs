using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using TMPro;
using Assets.Scripts.Model;
using Assets.ObjectPool;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Characters
{
    public class UICharacterValue : UICharacterValueBase, IPoolable
    {
        [SerializeField] private TMP_Text hp;
        [SerializeField] private TMP_Text defense;
        [SerializeField] private Image shieldImg;

        [SerializeField] private Sprite normalShield;
        [SerializeField] private Sprite goldShield;

        private BattleCharacter owner;
        private RectTransform rTransfrom;

        private bool isShowGold = false;
        private void Awake()
        {
            rTransfrom = GetComponent<RectTransform>();
        }
        public void OnSpawn()
        {
            if(owner != null)
            {
                isShowGold = false;
                shieldImg.overrideSprite = normalShield;
                shieldImg.SetNativeSize();

                gameObject.SetActive(true);
            }
        }
        public override void SetOwner(BattleCharacter owner)
        {
            this.owner = owner;

            owner.OnCharacterValueChanged += ChangeValue;
            //owner.OnCharacterDead += DestroyThisUI;

            ChangeValue();

            Vector2 pos = Camera.main.WorldToScreenPoint(owner.transform.position);

            this.rTransfrom.position = pos;
        }

        private void ChangeValue()
        {
            hp.text = owner.character.CurHP.ToString();
            defense.text = owner.character.CurDEF.ToString();

            if(owner.character.isDefend && !isShowGold)
            {
                isShowGold = true;
                shieldImg.overrideSprite = goldShield;
                shieldImg.SetNativeSize();
            }
            else if(!owner.character.isDefend && isShowGold)
            {
                isShowGold = false;
                shieldImg.overrideSprite = normalShield;
                shieldImg.SetNativeSize();
            }
        }
        public override void ClearOwner()
        {
            if (owner == null) return;

            owner.OnCharacterValueChanged -= ChangeValue;

            this.owner = null;
        }
        public void OnDeSpawn()
        {
            if (owner == null) return;

            owner.OnCharacterValueChanged -= ChangeValue;
        }
        private void OnDisable()
        {
            //if (owner == null) return;

            //owner.OnCharacterValueChanged -= ChangeValue;
            //owner.OnCharacterDead -= DestroyThisUI;
        }
    }
}
