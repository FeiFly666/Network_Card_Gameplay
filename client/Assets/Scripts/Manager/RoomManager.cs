using Common;
using Common.Model;
using NetMessage;
using System;
using System.Collections.Generic;
using UnityEngine;


namespace Assets.Scripts.Manager
{
    public class RoomManager :Singleton<RoomManager>
    {
        private const int MaxRoomMessages = 100;
        private Room currentRoom;
        public System.Action<Room> OnRoomInfoChanged;

        //当前房间聊天ID
        public string CurrentRoomChatID => currentRoom?.RoomChatID ?? string.Empty;
        //当前是否允许房间聊天
        public bool CanSendRoomChat => !string.IsNullOrWhiteSpace(CurrentRoomChatID);

        public void RefreshRoom(RoomInfo roomInfo)
        {
            string userID = PlayerInfoManager.Instance.userID;
            if (roomInfo == null || !roomInfo.Players.Exists(player => player.userID == userID))
            {
                EndRoomChat();
                currentRoom = null;
                OnRoomInfoChanged?.Invoke(null);
                return;
            }

            if(currentRoom == null || currentRoom.ID != roomInfo.roomID || currentRoom.RoomChatID != roomInfo.roomChatID)
            {
                EndRoomChat();
                currentRoom = new Room();
                currentRoom.ID = roomInfo.roomID;
                currentRoom.RoomChatID = roomInfo.roomChatID;
            }
            //bool isSelfIn = false;

            currentRoom.Players.Clear();

            foreach(var playerInfo in roomInfo.Players)
            {
                Player player = new Player();
                player.ready = playerInfo.Ready;
                player.id = playerInfo.userID;
                player.mainCharcterID = playerInfo.playerData.mainCharacterID;
                player.nickname = playerInfo.playerData.nickName;
                //if(player.id == PlayerInfoManager.Instance.userID) { isSelfIn = true; };
                currentRoom.Players.Add(player);
            }
            foreach (var message in roomInfo.roomMessages)
            {
                AddRoomMessage(message);
            }

            OnRoomInfoChanged?.Invoke(currentRoom);
        }

        public bool AddRoomMessage(ChatMessageData message)
        {
            if (!CanSendRoomChat || message == null || message.roomChatID != CurrentRoomChatID) return false;
            if (string.IsNullOrWhiteSpace(message.messageID)) return false;

            var messages = currentRoom.roomMessages;
            int index = messages.Count;

            for(int i = 0;i < messages.Count; i++)
            {
                if (messages[i].messageID == message.messageID) return false;

                if (index == messages.Count && messages[i].serverTime > message.serverTime)
                {
                    index = i;
                }
            }
            //房间缓存已满，且该消息比所有缓存消息都早，弃掉
            if (index == 0 && messages.Count >= MaxRoomMessages)
            {
                return false;
            }

            messages.Insert(index, message);
            if (messages.Count > MaxRoomMessages)
            {
                messages.RemoveAt(0);
            }
            return true;
        }

        public void EndRoomChat()
        {
            if (currentRoom == null) return;
            currentRoom.ClearMessages();
            currentRoom.RoomChatID = string.Empty;
        }

        public IReadOnlyList<ChatMessageData> GetRoomMessages()
        {
            if(currentRoom == null) return Array.Empty<ChatMessageData>();
            return currentRoom.roomMessages;
        }
        public int GetPlayerRoomPos()
        {
            if (currentRoom == null || currentRoom.Players == null) return -1;
            for(int i = 0; i< currentRoom.Players.Count; i++)
            {
                Player p = currentRoom.Players[i];
                if(p.id == PlayerInfoManager.Instance.userID)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
