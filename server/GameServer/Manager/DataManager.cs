using Common;
using Common.Data;
using Common.Model;
using GameServer.Model;
using GameServer.Model.CharacterSpecialEffect;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GameServer.Manager
{
    public class DataManager :Singleton<DataManager>
    {
        public Dictionary<string, CardData> m_cards = new Dictionary<string, CardData>();
        public Dictionary<string, CharacterData> m_characters = new Dictionary<string, CharacterData>();
        public Dictionary<string, BuffData> m_buffs = new Dictionary<string,BuffData>();
        public Dictionary<string, BuffEffectData> m_buffEffects = new Dictionary<string, BuffEffectData>();
        public Dictionary<string, SkillData> m_Skills = new Dictionary<string, SkillData>();
        public Dictionary<string, CharacterSpecialEffectData> m_chaSpeicalEffect = new Dictionary<string, CharacterSpecialEffectData>();

        private readonly string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config\\");

        public readonly string DbConnectionString = "Server=49.233.150.200,1433;Database=CardBattleDb;User Id=sa;Password=Chenyan123q;TrustServerCertificate=True;";
        public void Init()
        {
            Console.WriteLine("data manager : start init data");

            string json = File.ReadAllText(this.configPath + "Card.json");
            m_cards = JsonConvert.DeserializeObject<Dictionary<string, CardData>>(json);

            Console.WriteLine("data manager : card data finish");

            json = File.ReadAllText(this.configPath + "Character.json");
            m_characters = JsonConvert.DeserializeObject<Dictionary<string, CharacterData>>(json);

            Console.WriteLine("data manager : character data finish");

            json = File.ReadAllText(this.configPath + "Buff.json");
            m_buffs = JsonConvert.DeserializeObject<Dictionary<string, BuffData>>(json);

            Console.WriteLine("data manager : buff data finish");

            json = File.ReadAllText(this.configPath + "BuffEffect.json");
            m_buffEffects = JsonConvert.DeserializeObject<Dictionary<string, BuffEffectData>>(json);

            Console.WriteLine("data manager : buff effect data finish");

            json = File.ReadAllText(this.configPath + "Skill.json");
            m_Skills = JsonConvert.DeserializeObject<Dictionary<string, SkillData>>(json);

            Console.WriteLine("data manager : skill data finish");

            json = File.ReadAllText(this.configPath + "SpecialEffects.json");
            m_chaSpeicalEffect = JsonConvert.DeserializeObject<Dictionary<string, CharacterSpecialEffectData>>(json);

            Console.WriteLine("data manager : character special effect data finish");

            Console.WriteLine("data manager : data init finish");
        }
    }
}
