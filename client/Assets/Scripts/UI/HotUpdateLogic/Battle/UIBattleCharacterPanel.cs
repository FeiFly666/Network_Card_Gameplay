using Assets.Scripts.Manager;
using Assets.Scripts.Model;
using Assets.Scripts.UI;
using Common.Data;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Serialization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.GraphicsBuffer;

public class UIBattleCharacterPanel : UIWindow
{
    private enum ActionSelectType
    {
        None,
        Attack,
        Skill
    }
    [SerializeField] private Button characterAttack;
    [SerializeField] private Button characterDefend;
    [SerializeField] private Button characterRemove;
    [SerializeField] private Button characterSkill;
    [SerializeField] private Button characterCancleRemove;
    [SerializeField] private Image arrow;
    [SerializeField] private TMP_Text tips;
    [SerializeField] private GameObject tipsGo;
    private BattleCharacter currentCharacter;

    private RectTransform rTransform;

    [SerializeField]private Vector2 originPos = new Vector2(5500,400);

    //private bool isSelectingEnemy = false;
    private ActionSelectType currentSelectType = ActionSelectType.None;
    private TargetType currentTargetType;

    private void Awake()
    {
        rTransform = this.GetComponent<RectTransform>();
    }
    public override void OnOpen()
    {
        this.rTransform.position = originPos;
        base.OnOpen();
        BattleCharacterManager.Instance.OnCharacterClicked += HandleNewCharacterClicked;
        BattleCharacterManager.Instance.OnCharacterStateChanged += HandleCharacterStateChange;
        BattleCharacterManager.Instance.OnCharacterRemoved += CheckRemovedCharacter;
        BattleManager.Instance.OnSubmitPhaseChanged += HidePanel;
    }
    void Start()
    {
        characterRemove.onClick.RemoveAllListeners();
        characterRemove.onClick.AddListener(SendRemoveCurrentCharacter);

        characterDefend.onClick.RemoveAllListeners();
        characterDefend.onClick.AddListener(SendCurrentCharacterDefend);
        characterDefend.onClick.AddListener(HidePanel);

        characterAttack.onClick.RemoveAllListeners();
        characterAttack.onClick.AddListener(HandleAttack);

        characterCancleRemove.onClick.RemoveAllListeners();
        characterCancleRemove.onClick.AddListener(SendCharacterCancleRemove);
        characterCancleRemove.onClick.AddListener(HidePanel);

        characterSkill.onClick.RemoveAllListeners();
        characterSkill.onClick.AddListener(HandleSkill);
    }

    private void HandleNewCharacterClicked(BattleCharacter character)
    {
        if(character ==  null)//点空消失
        {
            HidePanel();
            return;
        }
        if (character.isDead) return;

        bool isPlayerCharacter = character.ownerID == PlayerInfoManager.Instance.userID;

        //当前没有进入目标选择状态
        if (currentCharacter == null || currentSelectType == ActionSelectType.None)
        {
            if (!isPlayerCharacter) return;

            //重复点击当前角色，关闭面板
            if (character == currentCharacter)
            {
                HidePanel();
                return;
            }

            currentCharacter = character;
            ShowPanel();
            return;
        }
        //当前正在选择目标
        bool isSameOwner = currentCharacter.ownerID == character.ownerID;

        switch (currentTargetType)
        {
            case TargetType.SelectEnemy:
                {
                    if (isSameOwner)
                    {
                        if (character == currentCharacter)
                        {
                            HidePanel();
                            return;
                        }
                        // 点击其他友军，切换操作角色
                        currentCharacter = character;
                        ShowPanel();
                        return;
                    }
                    //主角色保护限制
                    if (character.character.isMain && BattleCharacterManager.Instance.IsEnemyHasCharacters())
                    {
                        return;
                    }

                    break;
                }

            case TargetType.SelectAlly:
                {
                    if (!isSameOwner) return;
                    break;
                }

            default:
                return;
        }

        SendSelectedAction(character.character.ID);
        ShowArrow(character);
    }
    private void HandleSkill()
    {
        if (currentCharacter == null) return;
        if(!DataManager.Instance.skillData.TryGetValue((currentCharacter.character.data.SkillID), out var skill))return;

        BeginSelectTarget(ActionSelectType.Skill,skill.TargetType);
    }
    private void HandleAttack()
    {
        if (currentCharacter == null) return;
        BeginSelectTarget(ActionSelectType.Attack, currentCharacter.character.data.AttackType);
    }
    //判断本次行动是否需要玩家选择目标。
    private void BeginSelectTarget(ActionSelectType selectType, TargetType targetType)
    {
        currentSelectType = selectType;
        currentTargetType = targetType;

        switch (targetType)
        {
            case TargetType.Self:
                {
                    SendSelectedAction(currentCharacter.character.ID);
                    HidePanel();
                    break;
                }

            case TargetType.AllEnemies:
            case TargetType.AllAllies:
                {
                    SendSelectedAction(-1);
                    HidePanel();
                    break;
                }

            case TargetType.SelectEnemy:
            case TargetType.SelectAlly:
                {
                    CharacterSelectTarget();
                    break;
                }
        }
    }
    private void SendSelectedAction(int targetID)
    {
        switch (currentSelectType)
        {
            case ActionSelectType.Attack:
                SendCharacterAttackRequest(targetID);
                break;

            case ActionSelectType.Skill:
                SendCharacterSkillRequest(targetID);
                break;
        }
    }
    private void CheckRemovedCharacter(BattleCharacter removed)
    {
        if(removed ==  currentCharacter)
        {
            HidePanel();
        }
    }
    private void CharacterSelectTarget()
    {
        tipsGo.SetActive(true);
        switch (currentTargetType)
        {
            case TargetType.SelectEnemy:
                tips.text = "请点击对方角色作为目标";
                break;

            case TargetType.SelectAlly:
                tips.text = "请点击己方角色作为目标";
                break;
        }
        tips.color = currentSelectType == ActionSelectType.Attack ? Color.black : Color.red;
    }
    private void SendCharacterAttackRequest(int targetID)
    {
        if (currentCharacter != null)
            BattleCharacterManager.Instance.SendCharacterAttackRequest(currentCharacter, targetID);
    }
    private void SendCharacterSkillRequest(int targetID = -1)
    {
        if(currentCharacter != null)
            BattleCharacterManager.Instance.SendCharacterSkillRequest(currentCharacter, targetID);

    }
    private void SendCurrentCharacterDefend()
    {
        if (currentCharacter != null)
            BattleCharacterManager.Instance.SendCharacterDefendRequest(currentCharacter);
    }
    private void SendRemoveCurrentCharacter()
    {
        if (currentCharacter != null)
            BattleCharacterManager.Instance.SendRemoveCharacterRequest(currentCharacter.character.ID);
    }
    private void SendCharacterCancleRemove()
    {
        if(currentCharacter != null)
            BattleCharacterManager.Instance.SendCharacterCancleAction(currentCharacter);
    }
    private void HidePanel()
    {
        //this.gameObject.SetActive(false);
        this.gameObject.transform.position = originPos;
        currentCharacter = null;
        currentSelectType = ActionSelectType.None;
        tipsGo.SetActive(false);
        HideArrow();
    }
    private void ShowPanel()
    {
        Vector2 pos = Camera.main.WorldToScreenPoint(currentCharacter.transform.position);

        rTransform.position = pos;

        if(currentCharacter.targetID != -1)
        {
            if (BattleCharacterManager.Instance.TryGetCharacter(currentCharacter.targetID, out var enemy))
            {
                ShowArrow(enemy);
            }
            else
            {
                HideArrow();
            }
        }
        else
        {
            HideArrow();
        }
        characterDefend.interactable = currentCharacter.canDefend;
        characterAttack.interactable = currentCharacter.canAttack;
        characterSkill.interactable = currentCharacter.canUseSkill;
        characterRemove.interactable = !currentCharacter.character.isMain;
        characterCancleRemove.gameObject.transform.parent.gameObject.SetActive(currentCharacter.state != BattleCharacterState.None);

        currentSelectType = ActionSelectType.None;
        tipsGo.SetActive(false);
    }
    private void ShowArrow(BattleCharacter enemy)
    {
        Camera battleCamera = Camera.main;
        if (enemy == null || battleCamera == null)
        {
            HideArrow();
            return;
        }

        Vector3 worldPosition = enemy.transform.position + Vector3.up * 1.2f;
        Vector3 screenPosition = battleCamera.WorldToScreenPoint(worldPosition);

        if (screenPosition.z <= 0f ||
            !RectTransformUtility.ScreenPointToWorldPointInRectangle(
                rTransform, screenPosition, null, out Vector3 uiPosition))
        {
            HideArrow();
            return;
        }

        arrow.transform.position = uiPosition;
        arrow.gameObject.SetActive(true);
    }
    private void HandleCharacterStateChange(BattleCharacter character)
    {
        if (character != currentCharacter) return;
        characterCancleRemove.gameObject.transform.parent.gameObject.SetActive(currentCharacter.state != BattleCharacterState.None);
    }
    private void HideArrow()
    {
        arrow.gameObject.SetActive(false);
    }
    public override void OnClose()
    {
        base.OnClose();
        {
            BattleCharacterManager.Instance.OnCharacterClicked -= HandleNewCharacterClicked;
            BattleCharacterManager.Instance.OnCharacterStateChanged -= HandleCharacterStateChange;
            BattleCharacterManager.Instance.OnCharacterRemoved -= CheckRemovedCharacter;
            BattleManager.Instance.OnSubmitPhaseChanged -= HidePanel;
        }
    }
}
