using Assets.Scripts.Manager;
using Assets.Scripts.Service;
using Assets.Scripts.UI.Chat;
using Common.Model;
using NetMessage;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.Rooms
{
    public class UIRoomChat : MonoBehaviour
    {
        [Header("消息列表")]
        [SerializeField] private UIChatMessageList messageList;

        [Header("消息发送")]
        [SerializeField] private TMP_InputField messageInput;
        [SerializeField] private Button sendButton;

        private string roomChatID;

        private IReadOnlyList<ChatMessageData> messages;
        private void Awake()
        {
            sendButton.onClick.RemoveAllListeners();
            sendButton.onClick.AddListener(SendRoomChat);
        }
        private void OnEnable()
        {
            messages = RoomManager.Instance.GetRoomMessages();
            ChatManager.Instance.OnNewRoomMessageReceived += OnNewMessage;
            RoomManager.Instance.OnRoomInfoChanged += OnRoomInfoChanged;

            messageList.SetMessages(messages);
        }
        private void OnDisable()
        {
            ChatManager.Instance.OnNewRoomMessageReceived -= OnNewMessage;
            RoomManager.Instance.OnRoomInfoChanged -= OnRoomInfoChanged;
            messageList.Clear();
        }
        private void OnRoomInfoChanged(Room room)
        {
            if (room == null)
            {
                messages = null;
                messageList.Clear();
                return;
            }

            if (ReferenceEquals(messages, room.roomMessages))
                return;

            messages = room.roomMessages;
            messageList.SetMessages(messages);
        }
        private void SendRoomChat()
        {
            roomChatID = RoomManager.Instance.CurrentRoomChatID;

            if (string.IsNullOrWhiteSpace(roomChatID)) return;
            string text = messageInput.text.Trim();
            if (text.Length == 0) return;

            ChatService.Instance.SendChat(ChatChannel.ChatChannelRoom, text, roomChatID);
            messageInput.SetTextWithoutNotify(string.Empty);
            //messageInput.ActivateInputField();
        }
        /// <summary>
        /// 获得新消息
        /// </summary>
        private void OnNewMessage(ChatMessageData message)
        {
            bool isSelf = message.fromID == PlayerInfoManager.Instance.userID;
            messageList.NotifyNewMessage(isSelf);
        }
    }
}