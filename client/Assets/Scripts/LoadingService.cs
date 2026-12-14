using Assets.Scripts.Manager;
using Assets.Scripts.RedDot;
using Assets.Scripts.Service;
using Assets.Scripts.Util;
using Common.Network;
using NetMessage;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts
{
    public class LoadingService : MonoBehaviour
    {
        public static LoadingService Instance;
        private WaitForSecondsRealtime waitTime = new WaitForSecondsRealtime(2);
        private Coroutine heartCoroutine = null;
        private Message hearMessage;

        public string platform;

        [SerializeField] private bool isRelease = false;
        [SerializeField] public bool onlineHotUpdate = false;

        [SerializeField] public string ServerIP => isRelease ? "49.233.150.200" : "127.0.0.1";

        private bool isExitBoxShow = false;
        private void Awake()
        {
            if(Instance == null)
            {
                Instance = this;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;

                platform = "";

                if (Application.isMobilePlatform) platform = "android";
                else platform = "windows64";

                NetClient.Instance.Init();

                //DataManager.Instance.Init();
                PlayerInfoManager.Instance.Init();

                ChatService.Instance.Init();
                ChatManager.Instance.Init();

                RoomService.Instance.Init();
                BattleService.Instance.Init();

                FriendService.Instance.Init();
                FriendManager.Instance.Init();

                SpecialEffectsService.Instance.Init();
                SpecialEffectsManager.Instance.Init();

                NetClient.Instance.OnConnected += StartHeart;

                SettingManager.Instance.Init();

                hearMessage = new Message();
                hearMessage.Request = new RequestMessage();
                hearMessage.Request.Heart = new HeartCheckRequest();
            }
            else
            {
                if (Instance != this)
                {
                    Destroy(this.gameObject);
                    return;
                }
            }
        }
        private void Start()
        {
            NetClient.Instance.Start();
            DataManager.Instance.Start();
            //StartHeart();
        }

        private void Update()
        {
            MessageDispatcher.Instance.Update();

#if !UnityEdior
            if (Input.GetKeyDown(KeyCode.Escape) && !isExitBoxShow)
            {
                MessageBox.Show(UI.Common.MessageType.Warning, "确认退出游戏吗？", () =>
                {
                    NetClient.Instance.Close(true);
                    Application.Quit();
                    isExitBoxShow = false;
                }, () => { isExitBoxShow = false;  });
                isExitBoxShow = true;
            }
#endif

        }
        private void LateUpdate()
        {
            RedDotSystem.Instance.FlushPending();
        }
        private void StartHeart()
        {
            if (heartCoroutine != null)
            {
                StopCoroutine(heartCoroutine);
            }
            NetClient.Instance.lastCommunicateTime = Time.time;
            heartCoroutine = StartCoroutine(Heart());
        }
        IEnumerator Heart()
        {
            while (NetClient.Instance.isConnected)
            {
                yield return waitTime;

                NetClient.Instance.Send(hearMessage);

                if(Time.time - NetClient.Instance.lastCommunicateTime > 10f)
                {
                    Debug.Log("服务器超时");
                    NetClient.Instance.Close();

                    yield break;
                }

            }
            yield return null;
        }
    }
}
