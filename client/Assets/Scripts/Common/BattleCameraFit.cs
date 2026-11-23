using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.CommonScript
{
    [RequireComponent(typeof(Camera))]
    public class BattleCameraFit : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float referenceSize = 5f;
        [SerializeField, Min(0.01f)] private float referenceAspect = 16f / 9f;

        private Camera battleCamera;
        private float lastAspect;

        private void Awake()
        {
            battleCamera = GetComponent<Camera>();
            FitCamera();
        }

        private void LateUpdate()
        {
            // 切换分辨率或调整窗口大小后，重新适配。
            if (!Mathf.Approximately(battleCamera.aspect, lastAspect))
                FitCamera();
        }

        private void FitCamera()
        {
            lastAspect = battleCamera.aspect;

            float sizeMultiplier = Mathf.Max(1f, referenceAspect / lastAspect);
            battleCamera.orthographicSize = referenceSize * sizeMultiplier;
        }
    }
}
