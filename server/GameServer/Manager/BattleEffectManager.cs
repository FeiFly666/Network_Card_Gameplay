using Common.Data;
using Common.Model;
using GameServer.Model;
using GameServer.Utils;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.Manager
{
    public class BattleEffectManager
    {
        private BattleRoom room;

        public BattleEffectManager(BattleRoom room)
        {
            this.room = room;
        }
        public void ChangeCharacterAttribute(Character character, BuffData effectData)
        {
            foreach(var effectID in effectData.BuffEffects)
            {
                if (!DataManager.Instance.m_buffEffects.TryGetValue(effectID, out var effect))
                    continue;

                if (effect.ApplyType == ApplyType.Gain)
                    ApplyCharacterAttributeChange(character, effect);


            }

        }
        private void ApplyCharacterAttributeChange(Character character, BuffEffectData effect)
        {
            int param = effect.Param;

            switch (effect.EffectType)
            {
                case EffectType.Health:
                    {
                        if (param > 0)
                        {
                            int trueHealNum = Math.Max(0, character.CurMaxHP - character.CurHP);
                            param = Math.Min(trueHealNum, param);
                        }
                        character.CurHP += param;
                    }
                    break;
                case EffectType.Defence:
                    {
                        character.CurDEF += effect.Param;
                    }
                    break;
                case EffectType.Speed:
                    {
                        character.CurSpeed += effect.Param;
                    }
                    break;
                case EffectType.Power:
                    {
                        character.CurATK += effect.Param;
                    }
                    break;
                case EffectType.MaxHealth:
                    {
                        character.CurMaxHP += effect.Param;
                    }
                    break;
            }

            BattleEvent e = BattleUtil.GenerateAttributeChangeEvent(character.ID, effect.EffectType, param);

            e.paramS = effect.DataID;

            room.messageSystem.BroadCastEvent(e);
        }

        public void ApplyBattleAttributeChange(Character target, BuffEffectData effect, int battleGroup, Action<BattleEvent> addEvent)
        {
            int param = effect.Param;

            void Change(EffectType type, int current, int delta, Action<int> setValue, int min = 0, int max = int.MaxValue)
            {
                //被动提供超上限属性
                int upper = Math.Max(current, max);

                int newValue = (int)Math.Clamp((long)current + delta, min, upper);

                int actualChange = newValue - current;
                if (actualChange == 0)
                    return;

                BattleEvent e = BattleUtil.GenerateAttributeChangeEvent(target.ID, type, actualChange);

                e.battleGroup = battleGroup;
                e.paramS = effect.DataID;

                addEvent(e);
                setValue(newValue);
            }

            switch (effect.EffectType)
            {
                case EffectType.Health:
                    Change(EffectType.Health, target.CurHP, param, value => target.CurHP = value, 0, target.CurMaxHP);
                    break;

                case EffectType.MaxHealth:
                    {
                        int oldMaxHP = target.CurMaxHP;
                        Change(EffectType.MaxHealth, target.CurMaxHP, param, value => target.CurMaxHP = value, 1);
                        
                        if (target.CurMaxHP < oldMaxHP && target.CurHP > target.CurMaxHP)
                        {
                            Change(EffectType.Health, target.CurHP, target.CurMaxHP - target.CurHP, value => target.CurHP = value);
                        }

                        break;
                    }

                case EffectType.Power:
                    Change(EffectType.Power, target.CurATK, param, value => target.CurATK = value);
                    break;

                case EffectType.Defence:
                    Change(EffectType.Defence, target.CurDEF, param, value => target.CurDEF = value);
                    break;

                case EffectType.Speed:
                    Change(EffectType.Speed, target.CurSpeed, param, value => target.CurSpeed = value);
                    break;

                case EffectType.MP:
                    Change(EffectType.MP, target.CurMP, param, value => target.CurMP = value, 0, target.data.MP);
                    break;
            }
        }
    }
}
