using Assets.Scripts.RedDot;
using Common;
using NetMessage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Manager
{
    public class FriendManager : Singleton<FriendManager>
    {
        private Dictionary<string, FriendInfo> friends = new Dictionary<string, FriendInfo>();
        private Dictionary<long, FriendRequestInfo> requests = new Dictionary<long, FriendRequestInfo>();

        public Action<FriendInfo> OnFriendChange;
        public Action<string> OnRemoveFriend;

        public event Action OnRequestsChanged;

        public Action<PlayerSearchInfo> OnUpdateSearchedInfo;
        public Action OnFriendDataClear;
        public void Init()
        {
            RedDotSystem.Instance.CreateChain("FriendRequestChain",
                    RedDotKeys.Friend,
                    RedDotKeys.FriendRequest
                );
            RedDotSystem.Instance.CreateChain("FriendPrivateChatChain",
                    RedDotKeys.Friend,
                    RedDotKeys.PrivateChat
                );
        }
        public void CallActionForCurrentData()
        {
            /*foreach(var friend in friends.Values)
            {
                OnFriendChange(friend);
            }
            foreach(var request in requests.Values)
            {
                OnRequestChange(request);
            }*/
            foreach (var friend in friends.Values)
            {
                OnFriendChange?.Invoke(friend);
            }
        }
        public void UpdateInfo(UserFriendListChangedBroadcast message)
        {
            foreach(var friendInfo in message.Friends)
            {
                if(!friends.TryGetValue(friendInfo.Id, out var friend))
                {
                    FriendInfo newInfo = new FriendInfo();
                    friend = newInfo;
                    friends.Add(friendInfo.Id, friend);
                }
                friend.Id = friendInfo.Id;
                friend.Nickname = friendInfo.Nickname;
                friend.mainCharacterID = friendInfo.mainCharacterID;
                friend.Online = friendInfo.Online;

                Debug.Log($"处理玩家好友 {friend.Id}");
                OnFriendChange?.Invoke(friend);
            }

            ApplyRequestChanges(message);
        }
        public void UpdateSearchInfo(PlayerSearchInfo info)
        {
            OnUpdateSearchedInfo?.Invoke(info);
        }
        private void ApplyRequestChanges(UserFriendListChangedBroadcast message)
        {
            RedDotSystem system = RedDotSystem.Instance;
            bool changed = false;

            // 新增或更新好友申请
            foreach (var info in message.Requests)
            {
                requests[info.Id] = info;
                string key = RedDotKeys.FriendRequestItem(info.Id);
                //创建动态节点
                system.AddChildNode(RedDotKeys.FriendRequest,key);
                //激活当前申请的红点
                system.SetState(key, true);
                changed = true;
            }
            // 删除已经处理的好友申请
            if (message.removedRequestIDs != null)
            {
                foreach (long id in message.removedRequestIDs)
                {
                    if (!requests.Remove(id)) continue;
                    system.RemoveActiveNode(RedDotKeys.FriendRequestItem(id));
                    changed = true;
                }
            }

            // 整批数据处理完毕后统一通知UI
            if (changed)
            {
                OnRequestsChanged?.Invoke();
            }
        }
        public List<FriendRequestInfo> GetRequests()
        {
            return requests.Values
                .OrderByDescending(info => info.createTime)
                .ThenByDescending(info => info.Id)
                .ToList();
        }
        public void ClearFriendData()
        {
            foreach (long requestID in requests.Keys)
            {
                RedDotSystem.Instance.RemoveActiveNode(RedDotKeys.FriendRequestItem(requestID));
            }
            friends.Clear();
            requests.Clear();
            OnFriendDataClear?.Invoke();
        }
    }
}
