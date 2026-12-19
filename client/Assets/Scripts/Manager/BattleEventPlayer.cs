using Assets.Scripts.Model;
using Assets.Scripts.Util;
using Common.Data;
using NetMessage;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Remoting.Metadata.W3cXsd2001;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

namespace Assets.Scripts.Manager
{
    public class BattleEventPlayer : MonoBehaviour
    {
        public static BattleEventPlayer Instance;

        [Header("战斗播放间隔")]
        [SerializeField] private float attackInterval = 0.5f;
        [SerializeField] private float skillInterval = 0.75f;

        [SerializeField] public Transform battleTempRoot;

        private float currentActionInterval;

        private bool isPlaying = false;

        private Message playFinished;
        private Message playOneEventFinished;
        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                playFinished = new Message();
                playFinished.Request = new RequestMessage();
                playFinished.Request.battlePlayFinish = new BattlePlayingFinishRequest();

                playOneEventFinished = new Message();
                playOneEventFinished.Request = new RequestMessage();
                playOneEventFinished.Request.eventPlayFinish = new BattleEventPlayFinishRequest();
            }
            else if (Instance != this)
            {
                Destroy(this);
            }
        }
        public void StartPlaying()
        {
            if (!isPlaying)
            {
                StartCoroutine(PlayQueue());
            }

        }
        public void StopPlaying()
        {
            StopAllCoroutines();

            isPlaying = false;
            currentActionInterval = 0f;

            for (int i = battleTempRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = battleTempRoot.GetChild(i);

                if (child.TryGetComponent<BattleCharacter>(out var character))
                {
                    PoolManager.Instance.ReleaseGameObject(character);
                }
                else if (child.TryGetComponent<EffectObject>(out var effect))
                {
                    PoolManager.Instance.ReleaseGameObject(effect);
                }
                else
                {
                    PoolManager.Instance.ReleaseGameObject(child);
                }
            }

        }
        IEnumerator PlayQueue()
        {
            Debug.Log("开始播放事件");
            isPlaying = true;

            var playQueue = BattleManager.Instance.eventQueue;

            while (playQueue.Count > 0)
            {
                currentActionInterval = 0f;
                yield return PlayActionGroup();

                if(playQueue.Count > 0 && currentActionInterval > 0f)
                {
                    yield return new WaitForSeconds(currentActionInterval);
                }
            }

            isPlaying = false;

            NetClient.Instance.Send(playFinished);
        }

        private IEnumerator PlayActionGroup()
        {
            var playQueue = BattleManager.Instance.eventQueue;

            if (playQueue.Count == 0) yield break;
            BattleEvent firstEvent = playQueue.Dequeue();
            currentActionInterval = GetEventInterval(firstEvent.Type);

            yield return PlayEvent(firstEvent);

            while(playQueue.Count > 0 && IsSameActionGroup(firstEvent, playQueue.Peek()))
            {
                BattleEvent current = playQueue.Dequeue();
                currentActionInterval = Mathf.Max(GetEventInterval(current.Type), currentActionInterval);

                yield return PlayEvent(current);
            }
        }

        IEnumerator PlayEvent(BattleEvent e, bool waitForDeath = true)
        {
            switch (e.Type)
            {
                case BattleEvent.EventType.EventCharacterDefend:
                    if (BattleCharacterManager.Instance.TryGetCharacter(e.Id, out var defender))
                    {
                        defender.ShowDefend();
                    }

                    yield return new WaitForSeconds(1f);
                    break;

                case BattleEvent.EventType.EventCharacterAttack:
                    {
                        yield return PlayAttackAction(e, false);
                    }
                    break;
                case BattleEvent.EventType.EventCharacterAttributechange:
                    if (BattleCharacterManager.Instance.TryGetCharacter(e.Id, out var hurt))
                    {
                        EffectType effect = (EffectType)e.effectType;
                        BattleCharacterManager.Instance.HandleCharacterAttributeChange(e.Id, effect, e.Param);

                        if(effect == EffectType.Health && e.Param <= 0)
                        {
                            yield return hurt.PlayHit();
                        }
                    }
                    break;
                case BattleEvent.EventType.EventCharacterSkill:
                    {
                        yield return PlayAttackAction(e, true);
                    }
                    break;
                case BattleEvent.EventType.EventCharacterDie:
                    BattleCharacterManager.Instance.RemoveCharacter(e.Id, e.paramS, e.Param == 1);
                    if(waitForDeath)
                        yield return new WaitForSeconds(1f);
                    break;
                case BattleEvent.EventType.EventSpawnCharacter:
                    BattleEventHandler.HandleBattleEvent(e);
                    yield return new WaitForSeconds(0.01f);
                    break;
                    
            }
            playOneEventFinished.Request.eventPlayFinish.eventID = e.eventID;
            playOneEventFinished.Request.eventPlayFinish.eventBatchID = e.eventBatchID;

            NetClient.Instance.Send(playOneEventFinished);
        }
        private IEnumerator PlayAttackAction(BattleEvent e, bool isSkill)
        {
            var manager = BattleCharacterManager.Instance;

            if (!manager.TryGetCharacter(e.Id, out var attacker))
                yield break;

            AttackType attackType;
            TargetType targetType;

            int attackValue = attacker.character.CurATK;

            // 获取本次行动配置
            if (isSkill)
            {
                if (!DataManager.Instance.skillData.TryGetValue(attacker.character.data.SkillID, out var skill))
                {
                    Debug.LogError($"找不到技能配置：{attacker.character.data.SkillID}");

                    yield break;
                }

                attackType = skill.Type;
                targetType = skill.TargetType;

                attackValue += skill.Param;
            }
            else
            {
                attackType = attacker.character.data.CharacterType;
                targetType = attacker.character.data.AttackType;
            }
            //统一获取目标
            BattleTargets targets = manager.GetBattleTargets(attacker, e.actionID, targetType);

            int hitCount = Mathf.Max(1, e.Param);
            BattleAttackHandler handler = null;

            if (targets.HasTargets)
            {
                handler = isSkill ? attacker.PlaySkill(targets, hitCount) : attacker.PlayAttack(targets, hitCount);
            }
            else
            {
                Debug.LogWarning($"未找到行动目标，角色:{e.Id}，目标类型:{targetType}");
            }

            for (int i = 1; i <= hitCount; i++)
            {
                if (handler != null && !handler.Cancelled)
                {
                    yield return handler.WaitHit(i);
                }

                //防御受击表现
                if (handler != null && !handler.Cancelled && attackType == AttackType.Damage && attackValue > 0) 
                {
                    PlayDefendHit(targets);
                }

                //即使动画缺失或取消，也继续消费服务端结果
                yield return PlayHitResults(e, i, targets.isMultiTarget);
                handler?.MarkGroupPlayed(i);
            }

            if (handler != null)
                yield return handler.WaitFinish();

        }
        private void PlayDefendHit(BattleTargets targets)
        {
            foreach (var target in targets.targets)
            {
                if (target == null ||target.isDead ||target.character.CurHP <= 0)
                    continue;

                target.TryPlayDefendHit();
            }
        }
        private IEnumerator PlayHitResults(BattleEvent action, int battleGroup, bool isMultiTarget)
        {
            bool waitForDeath = battleGroup >= Mathf.Max(1, action.Param);

            var queue = BattleManager.Instance.eventQueue;
            if (!isMultiTarget)
            {
                while (queue.Count > 0 && IsHitResultEvent(action, queue.Peek(), battleGroup))
                {
                    yield return PlayEvent(queue.Dequeue(), waitForDeath);
                }

                yield break;
            }
            //群体按照目标分组,保证每个目标独立播放事件
            Dictionary<int, List<BattleEvent>> targetEvents = new();
            while (queue.Count > 0 && IsHitResultEvent(action, queue.Peek(), battleGroup))
            {
                BattleEvent result = queue.Dequeue();

                if (!targetEvents.TryGetValue(result.Id, out var events))
                {
                    events = new List<BattleEvent>();
                    targetEvents.Add(result.Id, events);
                }

                events.Add(result);
            }

            //不同目标并行播放
            List<Coroutine> routines = new();

            foreach (var events in targetEvents.Values)
            {
                routines.Add(StartCoroutine(PlayTargetResults(events, waitForDeath)));
            }

            foreach (var routine in routines)
            {
                if (routine != null)
                    yield return routine;
            }

        }
        private IEnumerator PlayTargetResults(List<BattleEvent> events, bool waitForDeath)
        {
            foreach (var e in events)
            {
                yield return PlayEvent(e, waitForDeath);
            }
        }
        private bool IsSameActionGroup(BattleEvent a, BattleEvent b)
        {
            return a.eventBatchID == b.eventBatchID && a.actionGroupID > 0 && a.actionGroupID == b.actionGroupID;
        }
        private bool IsHitResultEvent(BattleEvent skill, BattleEvent result, int battleGroup)
        {
            return IsResultEvent(skill, result) && result.battleGroup == battleGroup;
        }
        private bool IsResultEvent(BattleEvent action, BattleEvent result)
        {
            if(!IsSameActionGroup(action, result)) return false;

            return result.Type == BattleEvent.EventType.EventCharacterDie
                || result.Type == BattleEvent.EventType.EventCharacterHpDecrease || result.Type == BattleEvent.EventType.EventCharacterHpIncrease
                || result.Type == BattleEvent.EventType.EventCharacterAddBuff || result.Type == BattleEvent.EventType.EventCharacterRemoveBuff
                || result.Type == BattleEvent.EventType.EventCharacterAttributechange || result.Type == BattleEvent.EventType.EventSpawnCharacter;
        }
        private bool IsMultiTarget(TargetType targetType)
        {
            return targetType == TargetType.AllEnemies || targetType == TargetType.AllAllies;
        }
        private float GetEventInterval(BattleEvent.EventType type)
        {
            switch (type)
            {
                case BattleEvent.EventType.EventCharacterAttack:
                    return attackInterval;

                case BattleEvent.EventType.EventCharacterSkill:
                    return skillInterval;

                default:
                    return 0f;
            }
        }
    }
}
