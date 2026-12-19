using Common.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Model
{
    public class BattleTargets
    {
        //目标类型
        public TargetType targetType;
        //主目标,用于单体攻击近战移动等
        public BattleCharacter mainTarget;

        //所有表现目标
        public List<BattleCharacter> targets = new();

        //目标阵营中心
        public Vector2 centerPosition;

        //是否为群体类型
        public bool isMultiTarget => targetType == TargetType.AllEnemies || targetType == TargetType.AllAllies;
        public bool HasTargets => targets.Count > 0;
    }
}
