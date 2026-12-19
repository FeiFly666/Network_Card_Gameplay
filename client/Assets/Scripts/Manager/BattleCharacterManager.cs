using Assets.Scripts.Model;
using Assets.Scripts.Service;
using Assets.Scripts.UI.Battle;
using Assets.Scripts.Util;
using Common;
using Common.Data;
using Common.Model;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using static UnityEngine.GraphicsBuffer;

namespace Assets.Scripts.Manager
{
    public class BattleCharacterManager:MonoBehaviour
    {
        public static BattleCharacterManager Instance;
        private Dictionary<int, BattleCharacter> m_playerCharacters = new Dictionary<int, BattleCharacter>();
        private Dictionary<int, BattleCharacter> m_enemyCharacters = new Dictionary<int, BattleCharacter>();

        private Dictionary<int, int>m_characterRank = new Dictionary<int, int>();
        private List<BattleCharacter> m_allCharacters = new List<BattleCharacter>();

        private HashSet<int> m_lockedCharacters = new HashSet<int>();

        private const string CharacterInfoId = "UIBattleCharacterInfo";
        private BattleCharacter hoveredCharacter;

        public Action<BattleCharacter> OnCharacterClicked;
        public Action<BattleCharacter> OnCharacterAttributeChanged;

        public Action<BattleCharacter> OnPointerEnterCharacter;
        public Action<BattleCharacter> OnPointerExitCharacter;

        public Action<BattleCharacter> OnNewCharacterSpawn;
        public Action<BattleCharacter> OnCharacterRemoved;
        public Action<BattleCharacter> OnCharacterStateChanged;

        public bool CanAddPlayerCha => m_playerCharacters.Count < 4;

        public Vector2 playerCenter;
        public Vector2 enemyCenter;
        private void Awake()
        {
            if(Instance == null)
            {
                Instance = this;
            }
            else if(Instance != this)
            {
                Destroy(this);
            }
        }
        public void Init()
        {
            if (hoveredCharacter != null)
                HandlePointerExitCharacter(hoveredCharacter);

            foreach (var character in m_allCharacters)
            {
                if (character == null) continue;
                //通知UI释放血条、角色槽位等
                OnCharacterRemoved?.Invoke(character);
                PoolManager.Instance.ReleaseGameObject(character);
            }

            m_playerCharacters.Clear();
            m_enemyCharacters.Clear();
            m_allCharacters.Clear();
            m_characterRank.Clear();
            m_lockedCharacters.Clear();

            hoveredCharacter = null;
            //OnPointerEnterCharacter += OnPointerEnterCharacterFunc;
        }
        public void ClearAllCharacterActions()
        {
            m_lockedCharacters.Clear();

            foreach (var character in m_allCharacters)
            {
                if (character == null || character.isDead)
                {
                    continue;
                }
                character.ForceClearState();
            }
        }
        public void ClearCharacterLocks()
        {
            m_lockedCharacters.Clear();
        }
        public BattleTargets GetBattleTargets(BattleCharacter owner, int targetID, TargetType targetType)
        {
            BattleTargets result = new BattleTargets();
            result.targetType = targetType;

            if (!IsAlive(owner))
                return result;

            bool isSelfPlayer = owner.ownerID == PlayerInfoManager.Instance.userID;

            switch(targetType)
            {
                case TargetType.Self:
                    result.mainTarget = owner;
                    result.targets.Add(owner);
                    result.centerPosition = owner.transform.position;
                    break;
                case TargetType.SelectEnemy:
                case TargetType.SelectAlly:
                    {
                        if (!TryGetCharacter(targetID, out var target)) break;
                        if (!IsAlive(target)) break;

                        bool isSameOwner = target.ownerID == owner.ownerID;

                        if (targetType == TargetType.SelectEnemy && isSameOwner)
                            break;

                        if (targetType == TargetType.SelectAlly && !isSameOwner)
                            break;
                        result.mainTarget = target;
                        result.targets.Add(target);
                        result.centerPosition = target.transform.position;
                    }
                    break;
                case TargetType.AllEnemies:
                case TargetType.AllAllies:
                    {
                        bool isEnemy = targetType == TargetType.AllEnemies;

                        bool targetIsPlayerSide = isEnemy ? !isSelfPlayer : isSelfPlayer;
                        var characters = targetIsPlayerSide ? m_playerCharacters : m_enemyCharacters;

                        foreach (var target in characters.Values)
                        {
                            if (!IsAlive(target))
                                continue;

                            result.targets.Add(target);
                        }
                        result.centerPosition = targetIsPlayerSide ? playerCenter : enemyCenter;
                    }
                    break;
            }
            return result;
        }
        private bool IsAlive(BattleCharacter character)
        {
            return character != null && character.character != null && !character.isDead && character.character.CurHP > 0;
        }
        public void HandleCharacterClicked(BattleCharacter character)
        {
            if(BattleManager.Instance.CurrentPhase == BattlePhase.PhasePrepare)
                OnCharacterClicked?.Invoke(character);
        }
        public void HandleCharacterDefendCoolDownSync(int characterID, bool canDefend)
        {
            if(m_playerCharacters.TryGetValue(characterID, out BattleCharacter character))
            {
                character.canDefend = canDefend;
            }
        }
        public void HandleCharacterAttackCoolDownSync(int characterID, bool canAttack)
        {
            if (m_playerCharacters.TryGetValue(characterID, out BattleCharacter character))
            {
                character.canAttack = canAttack;
            }
        }
        public void HandleCharacterSkillCoolDownSync(int characterID, bool canUseSkill)
        {
            if (m_playerCharacters.TryGetValue(characterID, out BattleCharacter character))
            {
                character.canUseSkill = canUseSkill;
            }
        }
        public void HandleCharacterAttributeChange(int characterID, EffectType effect,int param)
        {
            if (TryGetCharacter(characterID, out BattleCharacter character))
            {
                character.ChangeValue(effect, param);

                if(effect == EffectType.Speed)
                {
                    CalculateRank();
                }

                OnCharacterAttributeChanged?.Invoke(character);
            }
        }
        public void HandlePointerEnterCharacter(BattleCharacter character)
        {
            OnPointerEnterCharacter?.Invoke(character);
            
            if (character == null || hoveredCharacter == character) return;

            if (hoveredCharacter != null)
                HandlePointerExitCharacter(hoveredCharacter);

            hoveredCharacter = character;

            UIManager.Instance.ShowUI<UIBattleCharacterInfoBase>(CharacterInfoId, (ui) =>
            {
                ui.OnPointerInNewCharacter(character);
            });
        }
        public void HandlePointerExitCharacter(BattleCharacter character)
        {
            OnPointerExitCharacter?.Invoke(character);

            if (hoveredCharacter != character) return;

            hoveredCharacter = null;
            UIManager.Instance.CloseUI(CharacterInfoId);
        }
        public bool IsEnemyHasCharacters()
        {
            if(m_enemyCharacters.Count >1) return true;

            if (m_enemyCharacters.Count == 0) return false;

            BattleCharacter enemyFirstEnemy = null;

            foreach(var character in m_enemyCharacters)
            {
                enemyFirstEnemy = character.Value;
            }

            return !enemyFirstEnemy.character.isMain;
        }
        public bool TryGetPlayerCharacter(int characterId, out BattleCharacter character)
        {
            return m_playerCharacters.TryGetValue(characterId, out character);
        }
        public bool TryGetEnemyCharacter(int characterId, out BattleCharacter character)
        {
            return m_enemyCharacters.TryGetValue(characterId, out character);
        }

        public bool TryGetCharacter(int characterId, out BattleCharacter character)
        {
            if(m_playerCharacters.TryGetValue(characterId, out character))
            {
                return true;
            }

            return m_enemyCharacters.TryGetValue(characterId, out character);
        }

        public bool SendSpawnCharacterRequest(UICard requester, Action<bool> callback)
        {
            bool result = BattleService.Instance.SendSpawnCharacter(requester.card.ID, requester.card.Data.TargetID[0],callback);
            return result;
        }

        public void SendRemoveCharacterRequest(int characterID)
        {
            if (!TryLockCharacter(characterID)) return;
            BattleService.Instance.SendRemoveCharacter(characterID,(success)=>
            {
                OnRecieveCharacterRemoveResponse(characterID, success);
            });
        }
        public void SendCharacterDefendRequest(BattleCharacter character)
        {
            int id = character.character.ID;
            if (!TryLockCharacter(id)) return;

            BattleService.Instance.SendCharacterDefend(character.character.ID,(success)=>
            {
                OnRecieveCharacterDefendResponse(id, success);
            });
        }
        public void SendCharacterAttackRequest(BattleCharacter character, int targetID)
        {
            int id = character.character.ID;
            if (!TryLockCharacter(id)) return;

            BattleService.Instance.SendCharacterAttack(character.character.ID, targetID, (success) =>
            {
                OnRecieveCharacterAttackResponse(id, targetID, success);
            });
        }
        public void SendCharacterSkillRequest(BattleCharacter character, int targetID = -1)
        {
            int id = character.character.ID;
            if (!TryLockCharacter(id)) return;
            BattleService.Instance.SendCharacterSkill(character.character.ID, (success) =>
            {
                OnRecieveCharacterSkillResponse(id, targetID, success);
            }, targetID);
        }
        public void SendCharacterCancleAction(BattleCharacter character)
        {
            if (character.state == BattleCharacterState.None) return;

            int id = character.character.ID;
            if (!TryLockCharacter(id)) return;

            BattleService.Instance.SendCharacterCancleAction(character.character.ID, (success) =>
            {
                OnRecieveCharacterCancleResponse(id, success);
            });
        }
        /// <summary>
        /// 尝试锁定角色并提交操作
        /// </summary>
        private bool TryLockCharacter(int characterID)
        {
            if (BattleManager.Instance.CurrentPhase != BattlePhase.PhasePrepare) return false;
            if (!TryGetPlayerCharacter(characterID, out var character)) return false;
            if (character == null || character.isDead) return false;

            return m_lockedCharacters.Add(characterID);
        }
        public void AddNewCharacter(int id, string dataID, string ownerID, bool isMain, BattleCharacterSnapshot snapshot = null)
        {
            if (TryGetCharacter(id, out _))
            {
                Debug.LogWarning($"角色已存在：{id}");
                return;
            }

            BattleCharacter character = BattleCharacterSpawner.Spawn(id, dataID, ownerID, isMain, snapshot);
            if (character == null) return;

            if (ownerID == PlayerInfoManager.Instance.userID)
                m_playerCharacters.Add(id, character);
            else
                m_enemyCharacters.Add(id, character);

            m_allCharacters.Add(character);

            CalculateRank();

            OnNewCharacterSpawn?.Invoke(character);
        }
        public void RemoveCharacter(int characterID, string ownerID, bool isDead)
        {
            Debug.Log($"character manager : remove character {characterID}");
            BattleCharacter cha = null;
            if(ownerID == PlayerInfoManager.Instance.userID)
            {
                if(!m_playerCharacters.TryGetValue(characterID, out cha))
                {
                    return;
                }
                m_playerCharacters.Remove(characterID);
            }
            else
            {
                if (!m_enemyCharacters.TryGetValue(characterID, out cha))
                {
                    return;
                }
                m_enemyCharacters.Remove(characterID);
            }
            m_allCharacters.Remove(cha);

            //避免保留已经移除的角色排名、操作锁和鼠标悬停引用
            m_lockedCharacters.Remove(characterID);
            m_characterRank.Remove(characterID);

            if (hoveredCharacter == cha)
                HandlePointerExitCharacter(cha);

            CalculateRank();

            OnCharacterRemoved?.Invoke(cha);

            cha.RemoveThisCharacter(isDead);

        }
        private void CalculateRank()
        {
            m_allCharacters.Sort((a,b)=>
            {
                if (a.character.CurSpeed != b.character.CurSpeed)
                {
                    return b.character.CurSpeed.CompareTo(a.character.CurSpeed);
                }

                if (a.character.data.Speed != b.character.data.Speed)
                {
                    return b.character.data.Speed.CompareTo(a.character.data.Speed);
                }

                return a.character.ID.CompareTo(b.character.ID);
            });
            for(int i = 0; i< m_allCharacters.Count; i++)
            {
                m_characterRank[m_allCharacters[i].character.ID] = i+1;
            }
        }
        public int GetCharacterRank(int characterID)
        {
            if(m_characterRank.ContainsKey(characterID))
                return m_characterRank[characterID];
            return -1;
        }
        private void OnRecieveCharacterDefendResponse(int characterID, bool success)
        {
            if (!m_lockedCharacters.Remove(characterID)) return;
            if (!success) return;

            if (!TryGetPlayerCharacter(characterID, out var character))
                return;

            character.ChangeState(BattleCharacterState.Defend);
            
        }
        private void OnRecieveCharacterRemoveResponse(int characterID, bool success)
        {
            if (m_lockedCharacters.Contains(characterID))
            {
                m_lockedCharacters.Remove(characterID);
            }
        }

        private void OnRecieveCharacterAttackResponse(int characterID, int targetID, bool success)
        {
            if (!m_lockedCharacters.Remove(characterID))
            {
                return;
            }
            if (!success) return;

            if (!TryGetPlayerCharacter(characterID, out var character))
                return;

            character.targetID = targetID;
            character.ChangeState(BattleCharacterState.Attack);
            OnCharacterStateChanged?.Invoke(character);
        }
        private void OnRecieveCharacterSkillResponse(int characterID, int targetID, bool success)
        {
            if (!m_lockedCharacters.Remove(characterID))
            {
                return;
            }
            if (!success) return;

            if (!TryGetPlayerCharacter(characterID, out var character))
                return;

            character.targetID = targetID;
            character.ChangeState(BattleCharacterState.Skill);
            OnCharacterStateChanged?.Invoke(character);
        }
        private void OnRecieveCharacterCancleResponse(int characterID, bool success)
        {
            if (!m_lockedCharacters.Remove(characterID))
            {
                return;
            }
            if (!success) return;

            if (!TryGetPlayerCharacter(characterID, out var character))
                return;

            character.ForceClearState();
            //OnCharacterStateChanged?.Invoke(character);
        }
        public void ApplySnapshot(BattleReconnectSnapshot snapshot)
        {
            foreach (var c in snapshot.Characters)
            {
                //AddCharacterFromSnapshot(c);
                AddNewCharacter(c.Id, c.dataID, c.ownerID, c.isMain, c);
            }

            foreach (var p in snapshot.pendingActions)
            {
                if (!TryGetPlayerCharacter(p.characterID, out var cha)) continue;

                if (p.actionType == CharacterActionType.ChaActionTypeDefend)
                {
                    cha.ChangeState(BattleCharacterState.Defend);
                    cha.targetID = -1;
                    if(BattleManager.Instance.CurrentPhase == BattlePhase.PhaseAction)
                    {
                        cha.ShowDefend();
                    }
                }
                else if (p.actionType == CharacterActionType.ChaActionTypeAttack)
                {
                    cha.targetID = p.targetID;
                    cha.ChangeState(BattleCharacterState.Attack);
                    OnCharacterStateChanged?.Invoke(cha);
                }
                else if (p.actionType == CharacterActionType.ChaActionTypeSkill)
                {
                    cha.targetID = p.targetID;
                    cha.ChangeState(BattleCharacterState.Skill);
                    OnCharacterStateChanged?.Invoke(cha);
                }
            }
        }
        
        
    }
}
