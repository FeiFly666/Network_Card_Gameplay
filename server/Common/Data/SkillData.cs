using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Data
{
    public enum AttackType
    {
        Damage,
        Heal,
        AttributeChange,
        AddBuff
    }
    public enum TargetType
    {
        Self,
        SelectEnemy,
        SelectAlly,
        AllEnemies,
        AllAllies
    }
    public class SkillData
    {
        public string DataID { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public AttackType Type { get; set; }
        public TargetType TargetType { get; set; }
        public int Param {  get; set; }
        public int HitCount { get; set; }
        public int Cost { get; set; }
        public string AttributeEffectID { get; set; } = string.Empty;
        public string BuffID { get; set; }

    }
}
