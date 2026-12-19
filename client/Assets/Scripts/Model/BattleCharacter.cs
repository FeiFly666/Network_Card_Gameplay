using Assets.ObjectPool;
using Assets.Scripts.Manager;
using Assets.Scripts.Util;
using Common.Data;
using Common.Model;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Assets.Scripts.Model
{
    public enum BattleCharacterState
    {
        None,
        Defend,
        Attack,
        Skill
    }
    public class BattleCharacter : MonoBehaviour,IPointerEnterHandler, IPointerExitHandler ,IPointerClickHandler, IPoolable
    {
        private const int ShieldHitNormalVFX = 101;
        private const int ShieldHitDefendVFX = 104;
        private const int ShieldBreakVFX = 102;
        private const int DefendStartVFX = 103;
        //public SpriteRenderer spriteRenderer;
        public Character character;
        public Animator anim;
        public string ownerID;

        [SerializeField] private Sprite[] stateIcons;
        [SerializeField] private Sprite deathSprite;
        [SerializeField] private SpriteRenderer iconRenderer;
        [SerializeField] private SpriteRenderer characterRenderer;
        [SerializeField] public Transform VisualRoot;

        [SerializeField] private Transform followVFXRoot;

        public BattleView battleView;

        [SerializeField] private GameObject defendObj;
        [SerializeField] private GameObject weaponObj;
        [SerializeField] public GameObject InfoPos;

        public int attackBattleGroup { get; private set; } = 1;

        public BattleTargets currentTargets { get; private set; }
        public int targetID = -1;
        public Vector2 targetPosition;

        public bool canDefend = true;
        public bool canAttack = true;
        public bool canUseSkill = false;

        private BattleAttackHandler currentActionHandler;

        public Action OnCharacterDead;
        public Action OnCharacterValueChanged;

        private Sprite originalSprite;
        private bool originalWeaponActive;

        private BattleCharacterState m_state;
        public BattleCharacterState state
        {
            get { return m_state; } 
            set
            {
                if (m_state == value) return;
                m_state = value;
                OnStateChanged();
            }
        }

        public bool isDead = false;

        public int skillBattleGroup;

        private EffectType lastPlayAttributeType = EffectType.None;
        private float m_lastPlayAttributeVFXTime = -1f;
        private void Awake()
        {
            anim = GetComponentInChildren<Animator>();
            battleView = GetComponentInChildren<BattleView>();

            originalSprite = characterRenderer.sprite;
            originalWeaponActive = weaponObj.activeSelf;
        }
        private void OnEnable()
        {
            BattleManager.Instance.OnSubmitPhaseChanged += ForceClearState;
            BattleManager.Instance.OnBattlePhaseChanged += HideDefend;
            BattleCharacterManager.Instance.OnCharacterRemoved += CheckIsTargetDead;
        }
        private void Init()
        {
            character.CurHP = character.data.HP;
            character.CurMaxHP = character.data.HP;
            character.CurATK = character.data.ATK;
            character.CurDEF = character.data.DEF;
            character.CurSpeed = character.data.Speed;
            character.Buffs = new List<Buff>();
            character.CurMP = 0;

            if(character.isMain)
            {
                character.CurMaxHP *= 2;
                character.CurHP *= 2;
            }
            canAttack = true;
            canDefend = true;
            canUseSkill = false;

            if (this.character.data.SkillID == string.Empty) return;
            if(!DataManager.Instance.skillData.TryGetValue(this.character.data.SkillID, out var skill))return;
            skillBattleGroup = skill.HitCount;
        }
        public void OnSpawn()
        {
            isDead = false;

            m_state = BattleCharacterState.None;
            targetID = -1;
            targetPosition = Vector2.zero;
            currentTargets = null;
            currentActionHandler = null;

            attackBattleGroup = 1;
            skillBattleGroup = 1;

            canAttack = true;
            canDefend = true;
            canUseSkill = false;

            lastPlayAttributeType = EffectType.None;
            m_lastPlayAttributeVFXTime = -1f;

            iconRenderer.gameObject.SetActive(false);
            defendObj.SetActive(false);
            weaponObj.SetActive(originalWeaponActive);

            characterRenderer.sprite = originalSprite;
            characterRenderer.color = Color.white;

            SetFacing(true);

            //恢复动画
            anim.enabled = true;
            anim.Rebind();
            anim.Update(0f);
        }
        public void OnDeSpawn()
        {
            isDead = true;

            currentActionHandler?.Close();
            currentActionHandler = null;

            StopAllCoroutines();

            if (battleView != null)
                battleView.RestoreHit();

            //清理跟随角色的属性特效
            for (int i = followVFXRoot.childCount - 1; i >= 0; i--)
            {
                Transform child = followVFXRoot.GetChild(i);

                if (child.TryGetComponent<EffectObject>(out var effect))
                {
                    PoolManager.Instance.ReleaseGameObject(effect);
                }
            }

            //禁用主角色组件
            if (TryGetComponent<MainCharacter>(out var main))
            {
                main.enabled = false;
            }

            enabled = false;

            currentTargets = null;
            character = null;
            ownerID = null;

            OnCharacterDead = null;
            OnCharacterValueChanged = null;
        }
        public void ChangeValue(EffectType effectType, int param)
        {
            bool needVFX = false;
            if (param > 0 || (param < 0 && DataManager.Instance.attributeLossVFXs.ContainsKey(effectType))) 
                needVFX = true;
            switch (effectType)
            {
                case EffectType.Health:
                    character.CurHP += param;
                    break;
                case EffectType.Defence:
                    int oldDEF = character.CurDEF;
                    character.CurDEF += param;

                    if(param < 0 && oldDEF > 0)
                    {
                        if(character.CurDEF <= 0)
                        {
                            PlayShielBreak();
                        }
                        else
                        {
                            PlayShieldHit();
                        }
                    }
                    break;
                case EffectType.Speed:
                    character.CurSpeed += param;
                    break;
                case EffectType.Power:
                    character.CurATK += param;
                    break;
                case EffectType.MaxHealth:
                    character.CurMaxHP += param;
                    break;
                case EffectType.MP:
                    character.CurMP += param;
                    break;
            }

            needVFX = needVFX && (effectType != lastPlayAttributeType || Time.time - m_lastPlayAttributeVFXTime > 0.3f);

            if (needVFX)
            {
                Vector2 playPos = effectType == EffectType.Health ? this.transform.position : Vector2.zero;

                if (effectType == EffectType.Health)
                {
                    VFXPlayer.Play(playPos + new Vector2(0, 0.25f), effectType, isGain: param > 0);
                }
                else
                    VFXPlayer.Play(playPos + new Vector2(-0.1f, 0.25f), effectType, followVFXRoot, isGain: param > 0);

                m_lastPlayAttributeVFXTime = Time.time;
                lastPlayAttributeType = effectType;
            }
            OnCharacterValueChanged?.Invoke();
        }
        public void PlayShieldHit()
        {
            Vector2 pos = transform.position;
            pos.y += 0.5f;
            if(!character.isDefend)
                VFXPlayer.Play(pos, ownerID != PlayerInfoManager.Instance.userID, ShieldHitNormalVFX);
            else
                VFXPlayer.Play(pos, ownerID != PlayerInfoManager.Instance.userID, ShieldHitDefendVFX);
        }
        public void TryPlayDefendHit()
        {
            if (isDead || character.CurHP <= 0) return;
            if (!character.isDefend || character.CurDEF <= 0) return;

            PlayShieldHit();
        }
        public void PlayShielBreak()
        {
            Vector2 pos = transform.position;
            pos.y += 0.5f;

            VFXPlayer.Play(pos, ownerID != PlayerInfoManager.Instance.userID, ShieldBreakVFX);
            //defendObj.gameObject.SetActive(false);
        }
        public void SetCharacterOwner(string playerID)
        {
            ownerID = playerID;
            Init();
        }
        public void SetFacing(bool faceRight)
        {
            Vector3 originScale = VisualRoot.transform.localScale;
            VisualRoot.localScale = new Vector3(Mathf.Abs(originScale.x) * (faceRight ? 1 : -1),originScale.y,originScale.z);
        }
        public void OnPointerEnter(PointerEventData data)
        {
            if (UnityEngine.Device.Application.isMobilePlatform && data.pointerId < 0)
                return;
            BattleCharacterManager.Instance.HandlePointerEnterCharacter(this);
            //Debug.LogWarning($"触发进入 {data.pointerId}");
        }
        public void OnPointerExit(PointerEventData data)
        {
            if (UnityEngine.Device.Application.isMobilePlatform && data.pointerId < 0)
                return;
            BattleCharacterManager.Instance.HandlePointerExitCharacter(this);
            //Debug.LogWarning($"触发退出 {data.pointerId}");
        }
        public void OnPointerClick(PointerEventData data)
        {
            BattleCharacterManager.Instance.HandleCharacterClicked(this);
        }
        public void RemoveThisCharacter(bool isDead)
        {
            if (this.isDead) return;

            this.isDead = true;
            currentActionHandler?.Close();
            OnCharacterDead?.Invoke();

            if (isDead)
            {
                //StartCoroutine(Death());
                weaponObj.SetActive(false);
                anim.enabled = false;
                characterRenderer.sprite = deathSprite;

                transform.SetParent(BattleEventPlayer.Instance.battleTempRoot, true);
                PoolManager.Instance.ReleaseGameObject(this, 1f);
                return;
            }

            PoolManager.Instance.ReleaseGameObject(this);
        }
        private IEnumerator Death()
        {
            weaponObj.SetActive(false);
            anim.enabled = false;
            characterRenderer.sprite = deathSprite;
            yield return new WaitForSeconds(1f);
            Destroy(gameObject);
        }
        public void ForceClearState()
        {
            //HideDefend();
            if(BattleManager.Instance.CurrentPhase == NetMessage.BattlePhase.PhaseNone) { return; }
            ChangeState(BattleCharacterState.None);
            targetID = -1;
        }
        public void ChangeState(BattleCharacterState state)
        {
            this.state = state;
        }
        private void OnStateChanged()
        {
            iconRenderer.gameObject.SetActive(m_state != BattleCharacterState.None);

            iconRenderer.sprite = stateIcons[(int)m_state];
            if(state == BattleCharacterState.Defend)
            {
                targetID = -1;
            }
        }
        public void ShowDefend()
        {
            character.isDefend = true;

            Vector2 pos = transform.position;
            pos.y += 0.5f;

            VFXPlayer.Play(pos, ownerID != PlayerInfoManager.Instance.userID, DefendStartVFX);

            defendObj.SetActive(true);
            OnCharacterValueChanged?.Invoke();
        }
        public void HideDefend()
        {
            character.isDefend = false;
            defendObj.SetActive(false);

            OnCharacterValueChanged?.Invoke();
            //ChangeState(BattleCharacterState.None);
        }
        private void CheckIsTargetDead(BattleCharacter removedCharacter)
        {
            if (this.targetID == -1 || this.targetID != removedCharacter.character.ID) return;

            ForceClearState();
        }
        //无动画处理
        private BattleAttackHandler CreateFinishedHandler(int hitCount)
        {
            currentActionHandler = new BattleAttackHandler();

            for (int i = 0; i < hitCount; i++)
            {
                currentActionHandler.MarkHit();
            }

            currentActionHandler.MarkFinish();

            return currentActionHandler;
        }
        public BattleAttackHandler PlayAttack(BattleTargets targets, int hitCount)
        {
            if (targets == null || !targets.HasTargets)
                return null;
            currentTargets = targets;
            targetPosition = targets.centerPosition;

            attackBattleGroup = Mathf.Max(1, hitCount);
            if (battleView == null)
            {
                return CreateFinishedHandler(attackBattleGroup);
            }
            currentActionHandler = battleView.PlayAttackAnim(targets.mainTarget);
            
            return currentActionHandler;

        }
        public BattleAttackHandler PlaySkill(BattleTargets targets, int hitCount)
        {
            if (targets == null || !targets.HasTargets)
                return null;
            currentTargets = targets;
            targetPosition = targets.centerPosition;

            skillBattleGroup = Mathf.Max(1, hitCount);
            if (battleView == null)
            {
                return CreateFinishedHandler(hitCount);
            }

            switch (currentTargets.targetType)
            {
                case TargetType.SelectEnemy:
                case TargetType.SelectAlly:
                    currentActionHandler = battleView.PlaySelectSkillAnim(targets.mainTarget);
                    break;

                case TargetType.Self:
                case TargetType.AllEnemies:
                case TargetType.AllAllies:
                    currentActionHandler = battleView.PlaySkillAnim();
                    break;

                default:
                    return null;
            }
            return currentActionHandler;
        }
        public IEnumerator PlayHit()
        {
            if(battleView == null)
            {
                yield break;
            }
            yield return battleView.PlayHit();
        }
        private void OnDisable()
        {
            BattleManager.Instance.OnSubmitPhaseChanged -= ForceClearState;
            BattleManager.Instance.OnBattlePhaseChanged -= HideDefend;
            BattleCharacterManager.Instance.OnCharacterRemoved -= CheckIsTargetDead;
        }

    }
}
