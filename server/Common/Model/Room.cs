using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Model
{
    public class Room
    {
        public int ID { get; set; }
        public List<Player> Players { get; set; } = new List<Player>();
        public string RoomChatID { get; set; } = string.Empty;
        public int RoomPlayerNum { get; set; }
        public List<ChatMessageData> roomMessages { get; set; } = new List<ChatMessageData>();
        public virtual List<string> GetPlayerID()
        {
            var playerIDs = new List<string>();
            foreach (var player in Players)
            {
                playerIDs.Add(player.id);
            }
            return playerIDs;
        }
        public void AddRoomMessage(ChatMessageData newMessage)
        {
            if(roomMessages.Count >= 100)
            {
                roomMessages.RemoveAt(0);
            }
            roomMessages.Add(newMessage);
            return;
        }
        public void ClearMessages()
        {
            roomMessages.Clear();
        }
    }
}
