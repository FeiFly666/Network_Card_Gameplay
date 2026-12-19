using Common.Data;
using Common.Model;
using GameServer.Model;
using GameServer.Model.Battle;
using GameServer.Utils;
using NetMessage;
using System.Reflection;
using DrawRoundType = GameServer.Model.Battle.BattleDrawRule.DrawRoundType;

namespace GameServer.Manager
{
    public class BattleCardManager
    {
        private BattleRoom room;
        private Dictionary<int, Card> m_cards = new Dictionary<int, Card>();

        //private Dictionary<string, CardData> m_allCards = new Dictionary<string, CardData>();

        //private Dictionary<int, List<string>> m_qualityCards = new Dictionary<int, List<string>>();
        //private List<string> m_characterCards = new List<string>();

        private Dictionary<CardType, Dictionary<int, List<string>>>m_cardPools = new();

        private Random random = new Random();

        private Dictionary<string, int> m_nextPlayerSendCardNum = new Dictionary<string, int>();

        private Dictionary<int, int> qualityWeight = new Dictionary<int, int>
        {
            { 1, 70 },
            { 2, 30 },
            { 3, 30 }
        };

        private int maxQuality = 1;

        public BattleCardManager(BattleRoom battleRoom)
        {
            room = battleRoom;

            foreach(var card in DataManager.Instance.m_cards.Values)
            {
                CardType type = card.Type;
                int quality = card.Quality;

                if (type != CardType.Character && type != CardType.Gain)
                {
                    continue;
                }

                if(!m_cardPools.ContainsKey(type))
                {
                    m_cardPools[type] = new Dictionary<int, List<string>>();
                }

                if (!m_cardPools[type].ContainsKey(quality))
                {
                    m_cardPools[type][quality] = new List<string>();
                }

                m_cardPools[type][quality].Add(card.DataID);

                maxQuality = Math.Max(maxQuality, quality);
            }
        }
        public void InitPlayerSendCardNum()
        {
            foreach (var player in room.players.Keys)
            {
                m_nextPlayerSendCardNum.Add(player, BattleDrawRule.InitialDrawCount);
            }
        }
        public BattleEvent GiveCard(Player player, string cardData)
        {
            Card card = BattleUtil.CreateNewCard(cardData);
            if (card == null)
            {
                return null;
            }
            card.ID = room.currentFreeID++;
            if (player.battlePlayer.cards.ContainsKey(card.ID))
            {
                player.battlePlayer.cards[card.ID] = card;
            }
            else
            {
                player.battlePlayer.cards.Add(card.ID, card);
            }

            m_cards[card.ID] = card;

            BattleEvent e = new BattleEvent();

            e.Type = BattleEvent.EventType.EventDrawCard;
            e.Id = card.ID;
            e.dataID = cardData;
            e.actionID = -1;
            //添加消息
            return e;
        }
        public BattleEvent GiveFakeCard(Player player)
        {
            BattleEvent e = new BattleEvent();

            e.Type = BattleEvent.EventType.EventDrawCard;
            e.Id = -1;
            e.dataID = player.id;
            e.actionID = -1;
            //添加消息
            return e;
        }
        public void RemoveCard(string playerID, int cardID, int actionID, bool isDrop = false)
        {
            if(m_cards.ContainsKey(cardID))
            {
               m_cards.Remove(cardID);
            }
            room.players[playerID].battlePlayer.cards.Remove(cardID);

            BattleEvent e = new BattleEvent();
            e.actionID = actionID;
            e.Type = BattleEvent.EventType.EventDropCard;
            e.Id = cardID;

            e.Param = isDrop ? 1 : 0;

            room.messageSystem.BroadCastEvent(e);
        }
        private List<CardType> BuildDrawPlan(Player player, DrawRoundType roundType, int drawCount)
        {
            List<CardType> drawPlan = new List<CardType>();

            switch(roundType)
            {
                case DrawRoundType.Initial:
                {
                        for (int i = 0; i < BattleDrawRule.InitialCharacterCount; i++)
                        {
                            drawPlan.Add(CardType.Character);
                        }

                        for (int i = 0; i < BattleDrawRule.InitialAttributeCount; i++)
                        {
                            drawPlan.Add(CardType.Gain);
                        }
                        break;
                }
                case DrawRoundType.Character:
                {
                    for (int i = 0; i < drawCount; i++)
                    {
                        drawPlan.Add(CardType.Character);
                    }
                    break;
                }
                case DrawRoundType.Attribute:
                {
                    for (int i = 0; i < drawCount; i++)
                    {
                        drawPlan.Add(CardType.Gain);
                    }
                    break;
                }
                case DrawRoundType.Random:
                {
                    if(drawCount > 0 && NeedCharacter(player))
                    {
                        drawPlan.Add(CardType.Character);
                    }
                    while(drawPlan.Count < drawCount)
                    {
                        drawPlan.Add(RandomCardType());
                    }
                    break;
                }
            }
            return drawPlan;
        }

        public void DrawCard()
        {
            //分发消息
            Message message = new Message();
            DrawRoundType roundType = BattleDrawRule.GetDrawRoundType(room.round);

            foreach (var playerID in room.loadedPlayers)
            {
                Player player = room.players[playerID];

                message.Response = new ResponseMessage();
                message.Response.battleEvent = new BattleEventBroadcast();

                int maxDrawNum = m_nextPlayerSendCardNum[playerID];
                m_nextPlayerSendCardNum[playerID] = BattleDrawRule.BaseDrawCount;

                int drawCount = BattleDrawRule.GetActualDrawCount(player.battlePlayer.cards.Count, maxDrawNum);

                int drawNum = 0;

                var drawPlan = BuildDrawPlan(player, roundType, drawCount);

                foreach (CardType cardType in drawPlan)
                {
                    string cardID = RandomCard(cardType);
                    BattleEvent e = GiveCard(player, cardID);

                    if (e == null)
                    {
                        Console.WriteLine($"创建卡牌失败：{cardID}");
                        continue;
                    }
                    message.Response.battleEvent.Events.Add(e);
                    drawNum++;
                }
                //给获得卡牌的玩家具体数据
                room.messageSystem.SendToPlayer(player, message);

                message.Response = new ResponseMessage();
                message.Response.battleEvent = new BattleEventBroadcast();
                for (int i = 0; i < drawNum; i++)
                {
                    message.Response.battleEvent.Events.Add(room.cardManager.GiveFakeCard(player));
                }

                //给其他玩家假数据，主要目的是让其他玩家客户端更新该玩家的卡牌数量
                room.messageSystem.BroadCast(message, player);
            }

        }
        private bool NeedCharacter(Player player)
        {
            return player.battlePlayer.characters.Count == 1 && !HasCharacterCard(player);
        }
        private bool HasCharacterCard(Player player)
        {
            foreach(var card in player.battlePlayer.cards)
            {
                if (card.Value.Data.Type == CardType.Character) return true;
            }
            return false;
        }
        private CardType RandomCardType()
        {
            int roll = random.Next(100);
            if(roll < BattleDrawRule.RandomCharacterChance) return CardType.Character;
            else return CardType.Gain;
        }
        private string RandomCard(CardType cardType)
        {
            int quality = RandomQuality(cardType);

            List<string> cards = m_cardPools[cardType][quality];
            return cards[random.Next(cards.Count)];
        }
        private int RandomQuality(CardType cardType)
        {
            int totalWeight = 0;
            var qualityCards = m_cardPools[cardType];

            foreach (var qualityKV in qualityWeight)
            {
                int quality = qualityKV.Key;
                int weight = qualityKV.Value;
                if (!qualityCards.ContainsKey(quality)) continue;
                if (qualityCards[quality].Count == 0) continue;

                totalWeight += weight;

            }
            //if (totalWeight <= 0) return -1;
            if (totalWeight <= 0)
            {
                throw new InvalidOperationException($"卡池不存在有效品质权重：{cardType}");
            }
            int roll = random.Next(0, totalWeight);

            int currentWeight = 0;
            foreach(var qualityKV in qualityWeight)
            {
                int quality = qualityKV.Key;
                int weight = qualityKV.Value;
                if (!qualityCards.ContainsKey(quality)) continue;
                if (qualityCards[quality].Count == 0) continue;

                currentWeight += weight;

                if (roll < currentWeight) return quality;
            }
            return -1;
        }
        public void AddPlayerSendCardNum(string playerID, int num)
        {
            m_nextPlayerSendCardNum[playerID] = Math.Min(m_nextPlayerSendCardNum[playerID] + num, BattleDrawRule.MaxDrawCount);
        }
    }
}
