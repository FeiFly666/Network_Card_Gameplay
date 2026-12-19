using Assets.Scripts.Manager;
using Common.Data;
using System.Collections;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.UI.Main
{
    public class UISelectCharacterInfo : MonoBehaviour
    {
        [Header("基础数值")]
        [SerializeField] private TMP_Text characterName;
        [SerializeField] private TMP_Text characterDescription;
        [SerializeField] private TMP_Text characterHP;
        [SerializeField] private TMP_Text characterMP;
        [SerializeField] private TMP_Text characterDef;
        [SerializeField] private TMP_Text characterAttack;
        [SerializeField] private TMP_Text characterSpeed;

        [Header("技能")]
        [SerializeField] private TMP_Text characterSkillName;
        [SerializeField] private TMP_Text characterSkillDes;
        [SerializeField] private TMP_Text characterSkillDamage;
        [SerializeField] private TMP_Text characterSkillCost;
        [SerializeField] private TMP_Text characterSkillHitCount;
        [SerializeField] private TMP_Text characterSkillTip;

        [Header("普攻")]
        [SerializeField] private TMP_Text characterAttackText;
        [SerializeField] private TMP_Text characterAttackTip;
        [SerializeField] private TMP_Text characterAttackType;
        [SerializeField] private TMP_Text characterAttackDamage;
        [SerializeField] private TMP_Text characterAttackHitCount;
        [Header("特殊效果")]
        [SerializeField] private TMP_Text characterSpecialEffectText;
        private void OnEnable()
        {
            InitText();
        }
        public void InitText()
        {
            characterName.text = string.Empty;
            characterDescription.text = string.Empty;
            characterHP.text = string.Empty;
            characterDef.text = string.Empty;
            characterAttack.text = string.Empty;
            characterSpeed.text = string.Empty;
            characterMP.text = string.Empty;

            characterSkillName.text = string.Empty;
            characterSkillDes.text = string.Empty;
            characterSkillDamage.text = string.Empty;
            characterSkillHitCount.text = string.Empty;
            characterSkillTip.text = string.Empty;
            characterSkillCost.text = string.Empty;

            characterAttackText.text = string.Empty;
            characterAttackTip.text = string.Empty;
            characterAttackType.text = string.Empty;
            characterAttackDamage.text = string.Empty; ;
            characterAttackHitCount.text = string.Empty;

            characterSpecialEffectText.text = string.Empty;
        }

        public void ChangeInfo(string characterID)
        {
            if (!DataManager.Instance.characterData.TryGetValue(characterID, out var data))
            {
                return;
            }
            string attackTypeStr = string.Empty;
            string targetTypeStr = string.Empty;
            switch (data.AttackType)
            {
                case TargetType.Self:
                    targetTypeStr = "自身";
                    break;
                case TargetType.SelectEnemy:
                    targetTypeStr = "选定敌人";
                    break;
                case TargetType.SelectAlly:
                    targetTypeStr = "选定队友";
                    break;
                case TargetType.AllEnemies:
                    targetTypeStr = "敌人全体";
                    break;
                case TargetType.AllAllies:
                    targetTypeStr = "队友全体";
                    break;
            }
            switch (data.CharacterType)
            {
                case AttackType.Damage:
                    attackTypeStr = "打击";
                    break;
                case AttackType.Heal:
                    attackTypeStr = "治愈";
                    break;
                case AttackType.AttributeChange:
                    attackTypeStr = "属性变换";
                    break;
            }

            characterName.text = data.Name;
            characterDescription.text = data.Description;
            characterHP.text = $"血量：{data.HP}";
            characterMP.text = $"蓝量：{data.MP}";
            characterAttack.text = $"攻击力/回复量：{data.ATK}";
            characterDef.text = $"防御：{data.DEF}";
            characterSpeed.text = $"速度：{data.Speed}";

            characterAttackText.text = "攻击：";
            characterAttackTip.text = "（单段伤害，基于攻击力增加）";
            characterAttackType.text = $"攻击类型：{attackTypeStr} [{targetTypeStr}]";
            characterAttackDamage.text = "攻击伤害/回复：0";
            characterAttackHitCount.text = $"攻击段数：{data.AttackHitCount}";


            if (!DataManager.Instance.skillData.TryGetValue(data.SkillID, out var skillData))
            {
                return;
            }

            characterSkillName.text = $"技能：{skillData.Name}";
            characterSkillDes.text = skillData.Description;
            characterSkillDamage.text = $"技能伤害/回复：{skillData.Param}";
            characterSkillCost.text = $"技能消耗：{skillData.Cost}";
            characterSkillHitCount.text = $"技能段数：{skillData.HitCount}";
            characterSkillTip.text = "（单段伤害，基于攻击力增加）";

            characterSpecialEffectText.text = "特殊效果：（点击槽位装备）";
        }
    }
}