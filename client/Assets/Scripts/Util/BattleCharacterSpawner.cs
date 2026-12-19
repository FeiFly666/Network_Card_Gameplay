using Assets.Scripts.Manager;
using Assets.Scripts.Model;
using Common.Model;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Util
{
    internal class BattleCharacterSpawner
    {
        public static BattleCharacter Spawn(int id, string dataID, string ownerID, bool isMain,
                BattleCharacterSnapshot snapshot = null)
        {
            var dataManager = DataManager.Instance;

            if (!dataManager.characterData.TryGetValue(dataID, out var data))
            {
                Debug.LogError($"找不到角色配置：{dataID}");
                return null;
            }

            if (!dataManager.characterPrefabs.TryGetValue(dataID, out var prefab) || prefab == null)
            {
                Debug.LogError($"找不到角色预制体：{dataID}");
                return null;
            }

            BattleCharacter instance = PoolManager.Instance.GetGameObject(prefab, 4);

            instance.transform.SetParent(null, false);

            instance.character = new Character
            {
                ID = id,
                data = data,
                isMain = isMain
            };

            instance.SetCharacterOwner(ownerID);

            //恢复重连属性
            if (snapshot != null)
            {
                instance.character.CurHP = snapshot.Hp;
                instance.character.CurMaxHP = snapshot.maxHp;
                instance.character.CurATK = snapshot.Atk;
                instance.character.CurDEF = snapshot.Def;
                instance.character.CurSpeed = snapshot.Speed;
                instance.character.CurMP = snapshot.Mp;

                instance.canDefend = snapshot.canDefend;
                instance.canAttack = snapshot.canAttack;
                instance.canUseSkill = snapshot.canUseSkill;
            }

            instance.enabled = true;

            //主角色组件复用
            if (isMain)
            {
                if (!instance.TryGetComponent<MainCharacter>(out var main))
                {
                    main = instance.gameObject.AddComponent<MainCharacter>();
                }

                main.enabled = true;
            }

            return instance;
        }
    } 
}
