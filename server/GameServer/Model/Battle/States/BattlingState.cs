using Common.Data;
using Common.Model;
using GameServer.Manager;
using GameServer.Model.Battle.BattleCharaccterEffects.BattleEffectContexts;
using GameServer.Model.Battle.SkillHandler;
using GameServer.Utils;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using static System.Collections.Specialized.BitVector32;

namespace GameServer.Model.Battle.States
{
    class BattleEventRecord
    {
        public BattleEvent Event;
        public List<BattleCharacterSnapshot> BeforeCharacters;
        public List<BattleCardSnapshot> BeforeCards;
    }
    public enum AttackOrigin
    { 
        Player,
        FollowUp,
        Reflect,
        Skill
    }
    public class BattlingState : IState, IResumeState
    {
        protected BattleRoom room;
        public BattleState stateType { get; }
        public float timeLeft { get; set; }

        private float maxTime = 2f;

        private List<((string, int)key, BattleAction)> m_actions = new List<((string, int) key, BattleAction)>();
        private Dictionary<AttackType, SkillHandlerBase> m_SkillHandlers = new Dictionary<AttackType, SkillHandlerBase>();

        private List<BattleEvent> m_processEvents = new List<BattleEvent>();
        private List<BattleEventRecord> m_records = new List<BattleEventRecord> ();

        private Message broadCastPackage;

        private HashSet<string> m_finishedPlayers = new HashSet<string>();

        private HashSet<int> m_DefendCharacters = new HashSet<int>();

        private int currentBatchID = 0;
        private int eventID = 0;
        private int maxPlayEventID = -1;

        private int currentActionGroupID = 0;
        public BattlingState(BattleRoom room)
        {
            stateType = BattleState.Battle;
            this.room = room;

            broadCastPackage = new Message();
            broadCastPackage.Response = new ResponseMessage();
            broadCastPackage.Response.battleEvent = new BattleEventBroadcast();

            ChangeHPHandler hpHandHandler = new ChangeHPHandler(this);
            m_SkillHandlers[AttackType.Heal] = hpHandHandler;
            m_SkillHandlers[AttackType.Damage] = hpHandHandler;


        }
        public void Enter()
        {
            m_finishedPlayers.Clear();
            m_DefendCharacters.Clear();
            m_records.Clear();

            currentBatchID = room.round;
            eventID = 0;
            maxPlayEventID = -1;
            currentActionGroupID = 0;

            CalculateStateTime();
            timeLeft = maxTime;
            HandlePendingActions();
        }
        public void Resume()
        {
            int startID = maxPlayEventID + 1;

            string resumePlayer = room.lastPlayerId;

            var newEventList = new List<BattleEvent>();

            Message message = new Message();
            message.Response = new ResponseMessage();
            message.Response.Reconnect = room.BuildReconnectSnapshot(room.players[resumePlayer]);

            message.Response.Reconnect.enemyCardCount = 0;
            message.Response.Reconnect.selfCards.Clear();

            Console.WriteLine($"battle room {room.ID} : battle state resume  startEventID: {startID}");

            if (startID >= m_processEvents.Count)
            {
                room.messageSystem.SendToPlayer(room.players[resumePlayer], message);
                AddNewFinishPlayer(resumePlayer);
                return;
            }

            for(int i = startID; i< m_processEvents.Count; i++)
            {
                //if (m_processEvents[i].Type == BattleEvent.EventType.EventCharacterAttributechange) continue;
                newEventList.Add(m_processEvents[i]);
            }

            BattleEventRecord record = m_records.Find(r => r.Event == m_processEvents[startID]);

            message.Response.Reconnect.Characters.Clear();
            message.Response.Reconnect.Characters.AddRange(record.BeforeCharacters);

            room.messageSystem.SendToPlayer(room.players[resumePlayer], message);

            broadCastPackage.Response.battleEvent.Events.Clear();
            broadCastPackage.Response.battleEvent.Events.AddRange(newEventList);

            room.messageSystem.SendToPlayer(room.players[resumePlayer], broadCastPackage);
        }
        private void CalculateStateTime()
        {
            float totalTime = 0f;
            foreach(var actionkv in room.pendingBattleActions)
            {
                BattleAction action = actionkv.Value;
                if (action.chaActionType == CharacterActionType.ChaActionTypeAttack)
                {
                    totalTime += 5f;
                }
                else if(action.chaActionType == CharacterActionType.ChaActionTypeSkill)
                {
                    totalTime += 8f;
                }
                else
                {
                    totalTime += 1f;
                }
            }
            maxTime = totalTime;
        }
        public void Update()
        {
            timeLeft -= Time.deltaTime;
            if(timeLeft <= 0 || m_finishedPlayers.Count == room.loadedPlayers.Count)
            {
                //room.ChangeState(BattleState.SubmitBattle);
                //room.NewRoundStart();
                room.ChangeState(BattleState.RoundEnd);
                return;
            }
        }
        private void HandlePendingActions()
        {
            m_actions.Clear();

            InitActions();

            SortActions();

            SimulateProcess();

            broadCastPackage.Response.battleEvent.Events.AddRange(m_processEvents);

            room.messageSystem.BroadCast(broadCastPackage);
        }
        private void InitActions()
        {
            foreach(var actionkv in room.pendingBattleActions)
            {
                m_actions.Add((actionkv.Key, actionkv.Value));
            }

            room.pendingBattleActions.Clear();
            m_processEvents.Clear();
        }
        private void SortActions()
        {
            m_actions.Sort((a, b) =>
            {
                string playerAID = a.key.Item1;
                int characterAID = a.key.Item2;
                BattleAction actionA = a.Item2;

                string playerBID = b.key.Item1;
                int characterBID = b.key.Item2;
                BattleAction actionB = b.Item2;

                int aPriority = BattleUtil.GetActionPriority(actionA.chaActionType);
                int bPriority = BattleUtil.GetActionPriority(actionB.chaActionType);
                if (aPriority != bPriority)
                {
                    return aPriority.CompareTo(bPriority);
                }

                Character characterA = room.players[playerAID].battlePlayer.characters[characterAID];
                Character characterB = room.players[playerBID].battlePlayer.characters[characterBID];

                //当前速度高的优先
                if (characterA.CurSpeed != characterB.CurSpeed)
                {
                    return characterB.CurSpeed.CompareTo(characterA.CurSpeed);
                }

                //基础速度高的优先
                if (characterA.data.Speed != characterB.data.Speed)
                {
                    return characterB.data.Speed.CompareTo(characterA.data.Speed);
                }

                return characterAID.CompareTo(characterBID);
            });
        }

        private void SimulateProcess()
        {
            broadCastPackage.Response.battleEvent.Events.Clear();
            foreach(var ctx in m_actions)
            {
                string playerID = ctx.key.Item1;
                int characterID = ctx.key.Item2;

                BattleAction action = ctx.Item2;

                //到这个行动的时候这个角色可能已经死了
                if(!room.characterManager.IsCharacterExist(characterID))
                {
                    continue;
                }

                //开始一次新的角色行动
                currentActionGroupID++;

                //只要行动了就增加一点MP
                if (action.chaActionType != CharacterActionType.ChaActionTypeSkill &&
                room.players[playerID].battlePlayer.characters[characterID].CurMP < room.players[playerID].battlePlayer.characters[characterID].data.MP)
                {
                    BattleEvent mpIncrease = BattleUtil.GenerateAttributeChangeEvent(characterID, EffectType.MP, 1);
                    AddNewEvents(mpIncrease);
                    room.players[playerID].battlePlayer.characters[characterID].CurMP += 1;
                }
                switch (action.chaActionType)
                {
                    case CharacterActionType.ChaActionTypeDefend:
                        {
                            room.characterManager.CharacterDefend(characterID);
                            //角色防御事件
                            BattleEvent e1 = new BattleEvent();
                            e1.actionID = -1;
                            e1.Id = characterID;
                            e1.Type = BattleEvent.EventType.EventCharacterDefend;

                            AddNewEvents(e1);

                            room.players[playerID].battlePlayer.characters[characterID].isDefend = true;
                            m_DefendCharacters.Add(characterID);
                        }
                        break;
                    case CharacterActionType.ChaActionTypeAttack:
                        {
                            ExecuteAttack(characterID, action.Target?.Id ?? -1, AttackOrigin.Player);
                        }
                        break;
                    case CharacterActionType.ChaActionTypeSkill:
                        {
                            if (!room.characterManager.GetCharacterData(characterID, out var data))
                                continue;

                            if (!DataManager.Instance.m_Skills.TryGetValue(data.SkillID, out var skill))
                                continue;

                            ExecuteSkill(characterID, action.Target?.Id ?? -1, skill);
                            break;
                        }
                }
            }
        }
        private bool ExecuteAttack(int attackerID, int targetID, AttackOrigin origin)
        {
            // 每次真正执行时重新获取，不能沿用排队时的对象状态
            if (!room.characterManager.GetCharacter(attackerID, out var attacker) || attacker == null || attacker.CurHP <= 0)
                return false;

            room.characterManager.GetCharacterData(attackerID, out var data);
            if (!BattleUtil.TryResolveActionEffect(data.CharacterType, data.AttributeEffectID, out var attributeEffect))
                return false;

            //普通攻击和追击统一获取目标
            var targets = GetActionTargets(attacker, targetID, attacker.data.AttackType);

            if (targets.Count == 0)
                return false;

            int hitCount = Math.Max(1, attacker.data.AttackHitCount);

            //规范目标ID
            switch (attacker.data.AttackType)
            {
                case TargetType.Self:
                    targetID = attacker.ID;
                    break;

                case TargetType.AllEnemies:
                case TargetType.AllAllies:
                    targetID = -1;
                    break;
            }

            //首先播放攻击
            BattleEvent playAttack = new BattleEvent();
            //协议有点少，因为这是系统自动生成的不需要actionid，所以把actionid当成被攻击对象的id
            playAttack.actionID = targetID;
            playAttack.Id = attackerID;
            playAttack.Type = BattleEvent.EventType.EventCharacterAttack;

            AddNewEvents(playAttack);
            if (origin == AttackOrigin.FollowUp)
            {
                maxTime += 5f;
                timeLeft += 5f;
            }
            int actualHitCount = 0;
            bool isDefended = false;

            for (int i = 1; i<= hitCount; i++)
            {
                bool success = ExecuteHitGroup(attacker, targets, data.CharacterType, origin, i, ref isDefended, 
                    attributeEffect:attributeEffect);

                if (!success)
                    break;

                actualHitCount++;
            }

            //记录实际结算段数
            playAttack.Param = actualHitCount;

            if (attacker.CurHP > 0)
                NotifyAfterAttack(attacker, targetID, origin, isDefended);

            return true;
        }
        private bool ExecuteSkill(int attackerID, int targetID, SkillData skill)
        {
            if (!room.characterManager.GetCharacter(attackerID, out var attacker) || attacker == null || attacker.CurHP <= 0)
                return false;

            if (!BattleUtil.TryResolveActionEffect(skill.Type, skill.AttributeEffectID, out var attributeEffect))
                return false;

            SkillHandlerBase? handler = null;

            if (skill.Type != AttackType.AttributeChange)
            {
                if (!m_SkillHandlers.TryGetValue(skill.Type, out handler))
                    return false;
            }

            var targets = GetActionTargets(attacker, targetID, skill.TargetType);

            if (targets.Count == 0)
                return false;

            //重新判断魔力
            if (attacker.CurMP < skill.Cost)
                return false;

            // 技能消耗MP
            if (skill.Cost > 0)
            {
                BattleEvent costMP = BattleUtil.GenerateAttributeChangeEvent(attacker.ID, EffectType.MP, -skill.Cost);

                AddNewEvents(costMP);

                attacker.CurMP -= skill.Cost;
            }


            switch (skill.TargetType)
            {
                case TargetType.Self:
                    targetID = attacker.ID;
                    break;

                case TargetType.AllEnemies:
                case TargetType.AllAllies:
                    targetID = -1;
                    break;
            }
            BattleEvent playSkill = new BattleEvent();

            playSkill.Id = attacker.ID;
            playSkill.actionID = targetID;
            playSkill.Type = BattleEvent.EventType.EventCharacterSkill;

            AddNewEvents(playSkill);

            handler?.ReHandle();

            int hitCount = Math.Max(1, skill.HitCount);
            int actualHitCount = 0;
            bool isDefended = false;
            for (int i = 1; i <= hitCount; i++)
            {
                bool success = ExecuteHitGroup(attacker, targets, skill.Type, AttackOrigin.Skill, i, ref isDefended, skill, attributeEffect);
                if (!success)
                    break;

                actualHitCount++;
            }

            playSkill.Param = actualHitCount;
            return true;

        }
        private void ExecuteReflectDamage(Character attacker, int damage, int battleGroup)
        {
            if (damage <= 0 || attacker.CurHP <= 0)
                return;

            damage = Math.Min(damage, attacker.CurHP);
            BattleEvent changeHP =BattleUtil.GenerateAttributeChangeEvent( attacker.ID, EffectType.Health, -damage);

            changeHP.battleGroup = battleGroup;

            AddNewEvents(changeHP);
            attacker.CurHP -= damage;
        }
        private void ExecuteDamageHit(Character attacker, Character target, int battleGroup)
        {
            int damage = BattleUtil.CalculateDamage(attacker, target, battleGroup, out var defendDecrease);

            if (defendDecrease > 0)
            {
                BattleEvent changeDef = BattleUtil.GenerateAttributeChangeEvent(target.ID, EffectType.Defence, -defendDecrease);
                changeDef.battleGroup = battleGroup;

                AddNewEvents(changeDef);
                target.CurDEF -= defendDecrease;
            }

            if (damage > 0)
            {
                damage = Math.Min(damage, target.CurHP);
                BattleEvent changeHP = BattleUtil.GenerateAttributeChangeEvent(target.ID, EffectType.Health, -damage);
                changeHP.battleGroup = battleGroup;

                AddNewEvents(changeHP);
                target.CurHP -= damage;
                if (target.CurHP < 0)
                {
                    target.CurHP = 0;
                }
            }
/*            if (target.isDefend)
            {
                AttackBeDefended(attacker);
                DefendSuccess(target, battleGroup);
            }
            //触发受击特殊效果
            NotifyAfterDamage(attacker, target, origin, battleGroup);

            //如果target死亡则remove
            if (target.CurHP <= 0)
            {
                CharacterDie(target, battleGroup);
            }*/
        }
        private void ExecuteHealHit(Character attacker, Character target, int battleGroup)
        {
            int healNum = BattleUtil.CalculateHealNum(attacker, target, battleGroup);
            if (healNum <= 0) return;

            BattleEvent increaseHP = BattleUtil.GenerateAttributeChangeEvent(target.ID, Common.Data.EffectType.Health, healNum);
            increaseHP.battleGroup = battleGroup;

            AddNewEvents(increaseHP);
            target.CurHP += healNum;
        }
        private bool ExecuteHitGroup(Character attacker, List<Character> targets, AttackType attackType, AttackOrigin origin,
            int battleGroup, ref bool isDefended, SkillData? skill = null, BuffEffectData? attributeEffect = null)
        {
            if (attacker.CurHP <= 0)
                return false;
            //确定本段开始时的有效目标
            var hitTargets = targets.Where(t => t.CurHP > 0).OrderBy(t => t.ID).ToList();

            if (hitTargets.Count == 0)
                return false;

            bool isDamage = attackType == AttackType.Damage;
            int totalReflectDamage = 0;

            //阶段一：直接效果
            foreach (var target in hitTargets)
            {
                if (attackType == AttackType.AttributeChange)
                {
                    if (attributeEffect == null)
                        return false;

                    room.effectManager.ApplyBattleAttributeChange(target, attributeEffect, battleGroup, AddNewEvents);
                    continue;
                }
                if (skill != null)
                {
                    m_SkillHandlers[skill.Type].HandleSkill(attacker, target, skill, battleGroup);
                }
                else
                {
                    switch (attackType)
                    {
                        case AttackType.Damage:
                            ExecuteDamageHit(attacker, target, battleGroup);
                            break;
                        case AttackType.Heal:
                            ExecuteHealHit(attacker, target, battleGroup);
                            break;
                    }
                }
            }
            //阶段二：被动触发
            if (isDamage)
            {
                foreach (var target in hitTargets)
                {
                    if (target.isDefend)
                    {
                        isDefended = true;
                        AttackBeDefended(attacker);
                        if (target.CurHP > 0)
                            DefendSuccess(target, battleGroup);
                    }
                    if (target.CurHP <= 0) continue;

                    totalReflectDamage += NotifyAfterDamage( attacker,target, origin, battleGroup);
                }
            }
            //阶段三：反伤结算
            ExecuteReflectDamage(attacker, totalReflectDamage, battleGroup);

            foreach (var target in hitTargets)
            {
                if (target.CurHP <= 0 && room.characterManager.IsCharacterExist(target.ID))
                {
                    CharacterDie(target, battleGroup);
                }
            }

            //攻击者可能被反伤致死
            if (attacker.CurHP <= 0 && room.characterManager.IsCharacterExist(attacker.ID))
            {
                CharacterDie(attacker, battleGroup);
            }

            return true;
        }

        private List<Character> GetActionTargets(Character attacker, int targetID, TargetType targetType)
        {
            List<Character> targets = new List<Character>();

            switch (targetType)
            {
                case TargetType.Self:
                    {
                        targets.Add(attacker);
                        break;
                    }

                case TargetType.SelectEnemy:
                case TargetType.SelectAlly:
                    {
                        if (room.characterManager.GetCharacter(targetID, out var target) && target != null && target.CurHP > 0)
                        {
                            targets.Add(target);
                        }

                        break;
                    }

                case TargetType.AllEnemies:
                case TargetType.AllAllies:
                    {
                        if (!room.characterManager.GetCharacterOwner(attacker.ID, out var ownerID))
                            break;

                        string targetOwnerID = targetType == TargetType.AllEnemies ? room.GetEnemyID(ownerID) : ownerID;
                        var characters = room.players[targetOwnerID].battlePlayer.characters;

                        foreach (var character in characters.Values)
                        {
                            if (character.CurHP > 0)
                                targets.Add(character);
                        }

                        break;
                    }
            }
            return targets;
        }

        private void CharacterDie(Character target, int battleGroup = -1)
        {
            BattleEvent targetDie = new BattleEvent();
            room.characterManager.GetCharacterOwner(target.ID, out var targetPlayer);

            targetDie.Type = BattleEvent.EventType.EventCharacterDie;
            targetDie.Id = target.ID;
            targetDie.Param = 1;
            targetDie.paramS = targetPlayer;
            targetDie.actionID = -1;
            targetDie.battleGroup = battleGroup;
            AddNewEvents(targetDie);

            NotifyDeath(target, battleGroup);

            room.characterManager.RemoveCharacter(targetPlayer, target.ID);

        }
        public void AddNewEvents(BattleEvent e)
        {
            e.eventBatchID = this.currentBatchID;
            e.eventID = this.eventID++;

            e.actionGroupID = currentActionGroupID;

            BattleEventRecord record = new BattleEventRecord();

            record.Event = e;
            record.BeforeCharacters = new List<BattleCharacterSnapshot>();

            foreach(var player in room.players)
            {
                foreach(var character in player.Value.battlePlayer.characters)
                {
                    BattleCharacterSnapshot snapshot = BattleUtil.GenerateCharacterSnapShot(player.Value, character.Value);
                    snapshot.canDefend = room.characterManager.CanCharacterDefend(character.Value.ID);
                    snapshot.canAttack = room.characterManager.CanCharacterAttack(character.Value.ID);
                    snapshot.canUseSkill = room.characterManager.CanCharacterUseSkill(character.Value.ID);

                    record.BeforeCharacters.Add(snapshot);
                }
            }
            m_records.Add(record);
            m_processEvents.Add(e);
        }
        private void AttackBeDefended(Character attacker)
        {
            room.characterManager.CharacterCantAttack(attacker.ID);
            room.characterManager.CharacterCantSkill(attacker.ID);
        }
        private void DefendSuccess(Character character, int battleGroup = -1)//格挡成功
        {
            if (character.CurMP >= character.data.MP) return;

            //格挡成功增加MP
            BattleEvent mpIncrease = BattleUtil.GenerateAttributeChangeEvent(character.ID, EffectType.MP, 1);
            if(battleGroup != -1)mpIncrease.battleGroup = battleGroup;

            AddNewEvents(mpIncrease);
            character.CurMP += 1;
        }
        public void Exit()
        {
            RefreshCharacterStatus();
        }

        private void RefreshCharacterStatus()
        {
            foreach (var characterID in m_DefendCharacters)
            { 
                //到这个行动的时候这个角色可能已经死了
                if (!room.characterManager.IsCharacterExist(characterID))
                {
                    continue;
                }
                if (!room.characterManager.GetCharacterOwner(characterID, out var playerID))
                {
                    continue;
                }
                room.players[playerID].battlePlayer.characters[characterID].isDefend = false;
            }
        }

        public void AddNewFinishPlayer(string  playerID)
        {
            if(!m_finishedPlayers.Contains(playerID))
            {
                Console.WriteLine($"battle room {room.ID} : new player {playerID} battle animation finish play");
                m_finishedPlayers.Add(playerID);
            }
        }
        public void NewEventPlayFinish(int batchID, int eventID)
        {
            if (batchID != this.currentBatchID)
            {
                Console.WriteLine($"battle room {room.ID} : battle event finish request invaild");
                return;
            }

            maxPlayEventID = Math.Max(maxPlayEventID, eventID);
            Console.WriteLine($"battle room {room.ID} : battle event finish request recieve  [current maxPlayID {maxPlayEventID}]");
        }

        #region 特殊效果广播区域
        public void NotifyAfterAttack(Character attacker, int targetID, AttackOrigin origin, bool isDefended)
        {
            if (!room.characterManager.GetBattleCharacter(attacker.ID, out var attackerCha) || attackerCha == null)
                return;

            var context = new AfterAttackContext
            {
                targetID = targetID,
                isTargetDefended = isDefended,
                origin = origin,
                ExecuteAttack = id => ExecuteAttack(attacker.ID, id, AttackOrigin.FollowUp)
            };

            attackerCha.ApplyAfterAttackEffects(context);
        }
        //触发受击
        public int NotifyAfterDamage(Character attacker, Character target, AttackOrigin origion, int battleGroup)
        {
            if (!room.characterManager.GetBattleCharacter(target.ID, out var targetCha) || targetCha == null)
                return 0;

            room.characterManager.GetBattleCharacter(attacker.ID, out var attackerCha);

            int reflectDamage = 0;

            var context = new AfterDamageContext
            {
                attacker = attackerCha,
                isDefended = target.isDefend,
                battleGroup = battleGroup,
                AddEvent = AddNewEvents,
                origin = origion,
                ExecuteAttack = (origin, damage) =>
                {
                    if (origin == AttackOrigin.Reflect && damage > 0 && target.CurHP > 0)
                    {
                        reflectDamage += damage;
                    }
                }
            };

            targetCha.ApplyAfterDamageEffects(context);
            return reflectDamage;
        }
        //触发死亡
        private void NotifyDeath(Character deather, int battleGroup = -1)
        {
            if (!room.characterManager.GetBattleCharacter(deather.ID, out var targetCha) || targetCha == null)
                return;

            var context = new DeathContext
            {
                allies = room.characterManager.GetPlayerCharacters(deather.ID),
                battleGroup = battleGroup,
                AddEvent = AddNewEvents
            };

           targetCha.ApplyDeathEffects(context);
        }
        #endregion
    }
}
