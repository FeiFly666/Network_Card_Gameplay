using Common.Data;
using Common.Model;
using GameServer.Manager;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.Utils
{
    public static class BattleUtil
    {
        public static Card CreateNewCard(string cardData)
        {
            Card card = new Card();

            CardData data = null;
            if (!DataManager.Instance.m_cards.TryGetValue(cardData, out data))
            {
                return null;
            }
            card.Data = data;
            card.ID = -1;

            return card;
        }
        public static Character CreateNewCharacter(string characterData)
        {
            Character character = new Character();
            CharacterData data = null;
            if(!DataManager.Instance.m_characters.TryGetValue(characterData, out data))
            {
                return null;
            }
            character.data = data;
            character.ID = -1;

            return character;
        }
        public static int GetActionPriority(CharacterActionType actionType)
        {
            switch (actionType)
            {
                case CharacterActionType.ChaActionTypeSkill: return 1;
                case CharacterActionType.ChaActionTypeAttack: return 1; 
                case CharacterActionType.ChaActionTypeDefend: return 0;

            }
            return -1;
        }

        public static int CalculateDamage(Character attack, Character target, int hitIndex, out int defenceDamage)
        {
            int totalDamage = CalculateHitPower(attack, attack.data.AttackHitCount, hitIndex);
            totalDamage = Math.Max(0, totalDamage);

            int defendDecrease = Math.Max(0, target.CurDEF);

            defendDecrease = Math.Min(totalDamage, defendDecrease);

            totalDamage = Math.Max(totalDamage - defendDecrease, 0);

            if (target.isDefend)
            {
                defendDecrease = 0;
            }
            defenceDamage = defendDecrease;

            return totalDamage;
        }
        public static int CalculateSkillDamage(Character attack, Character target, SkillData skill, int hitIndex, out int defenceDamage)
        {
            int hitDamage = CalculateHitPower(attack, skill.HitCount, hitIndex);
            int totalDamage = Math.Max(0, hitDamage + skill.Param);

            int defendDecrease = Math.Max(0, target.CurDEF);

            defendDecrease = Math.Min(totalDamage, defendDecrease);

            totalDamage = Math.Max(totalDamage - defendDecrease, 0);

            if (target.isDefend)
            {
                defendDecrease = 0;
            }
            defenceDamage = defendDecrease;

            return totalDamage;
        }
        public static int CalculateHitPower(Character character, int hitCount, int hitIndex)
        {
            hitCount = Math.Max(1, hitCount);
            if (hitIndex < 1 || hitIndex > hitCount)
            {
                throw new ArgumentOutOfRangeException(nameof(hitIndex));
            }
            int basePower = character.data.ATK;
            int currentPower = character.CurATK;

            //当前力量低于基础力量，保留减益效果
            if (currentPower <= basePower)
            {
                return currentPower;
            }
            //额外力量
            int extraPower = currentPower - basePower;

            //多段攻击额外收益
            int comboBonus = Math.Min(extraPower, hitCount - 1);

            //额外总力量
            int totalExtraPower = extraPower + comboBonus;

            //额外力量平均分配到每一段
            int averagePower = totalExtraPower / hitCount;

            //无法平均分配的剩余力量
            int remainingPower = totalExtraPower % hitCount;

            int hitPower = basePower + averagePower;
            // 剩余力量优先分配给前面的攻击段
            if (hitIndex <= remainingPower)
            {
                hitPower++;
            }

            return hitPower;
        }
        public static int CalculateHealNum(Character attack, Character target, int hitIndex)
        {
            int totalHealNum = CalculateHitPower(attack, attack.data.AttackHitCount, hitIndex);

            int damagedNum = Math.Max(0, target.CurMaxHP - target.CurHP);
            return Math.Clamp(totalHealNum, 0, damagedNum);
        }
        public static int CalculateSkillHealNum(Character attack, Character target, SkillData skill ,int hitIndex)
        {
            int hitPower = CalculateHitPower(attack, skill.HitCount, hitIndex);
            int totalHealNum = hitPower + skill.Param;

            int damagedNum = Math.Max(0, target.CurMaxHP - target.CurHP);

            return Math.Clamp(totalHealNum, 0, damagedNum);
        }


        public static int CalculatePowerDecay(Character character)
        {
            int basePower = character.data.ATK;
            int currentPower = character.CurATK;

            if (currentPower <= basePower) return 0;
            int extraPower = currentPower - basePower;
            //根据角色普攻段数进行衰减
            int decayValue = Math.Max(1, character.data.AttackHitCount);
            return Math.Min(extraPower, decayValue);
        }

        public static BattleEvent GenerateAttributeChangeEvent(int characterID, EffectType type, int param)
        {
            BattleEvent e = new BattleEvent();
            e.Type = BattleEvent.EventType.EventCharacterAttributechange;
            e.effectType = (NEffectType)type;
            Console.WriteLine($"genearte attribute event : type :{type} change to Ntype {e.effectType}");
            e.Id = characterID;
            e.actionID = -1;
            e.Param = param;

            return e;
        }

        public static BattleCharacterSnapshot GenerateCharacterSnapShot(Player player, Character character)
        {
            BattleCharacterSnapshot snapshot = new BattleCharacterSnapshot();

            snapshot.Id = character.ID;
            snapshot.dataID = character.data.DataID;

            snapshot.maxHp = character.CurMaxHP;
            snapshot.Hp = character.CurHP;
            snapshot.Atk = character.CurATK;
            snapshot.Def = character.CurDEF;
            snapshot.Speed = character.CurSpeed;
            snapshot.Mp = character.CurMP;

            snapshot.isMain = character.isMain;
            snapshot.ownerID = player.id;

            return snapshot;
        }

        public static bool TryResolveActionEffect(AttackType attackType, string? effectID, out BuffEffectData? effect)
        {
            effect = null;
            switch (attackType)
            {
                case AttackType.Damage:
                case AttackType.Heal:
                    return true;

                case AttackType.AttributeChange:
                    {
                        if (string.IsNullOrWhiteSpace(effectID))
                            return false;

                        if (!DataManager.Instance.m_buffEffects.TryGetValue(effectID, out var data))
                            return false;

                        //目前只支持即时属性变化
                        if (data.ApplyType != ApplyType.Gain)
                            return false;

                        if (data.EffectType == EffectType.None || !Enum.IsDefined(typeof(EffectType), data.EffectType))
                            return false;

                        if (data.Param == 0)
                            return false;

                        effect = data;
                        return true;
                    }

                case AttackType.AddBuff:
                default:
                    return false;
            }
        }
    }
}
