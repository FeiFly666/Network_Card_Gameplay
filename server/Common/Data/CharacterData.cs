using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Data
{
    [Serializable]
    public class CharacterData
    {
        public string DataID {  get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public AttackType CharacterType { get; set; }
        public TargetType AttackType { get; set; }
        public int AttackHitCount { get; set; } = 1;
        public string AttributeEffectID { get; set; } = string.Empty;
        public int HP { get; set; }
        public int MP { get; set; }
        public int ATK { get; set; }
        public int DEF { get; set; }
        public int Speed { get; set; }
        public string SkillID { get; set; }
        public string PrefabPath { get; set; }
        public List<string> SpecialEffectIDs { get; set; } = new List<string>();

    }
}
