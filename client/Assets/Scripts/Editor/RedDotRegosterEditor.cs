using System;
using System.Linq;
using System.Reflection;
using Assets.Scripts.RedDot;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RedDotRegister))]
public class RedDotRegisterEditor : Editor
{
    private SerializedProperty targetProperty;
    private SerializedProperty modeProperty;
    private SerializedProperty keyProperty;

    // Inspector显示名称
    private string[] names;

    // 节点实际Key
    private string[] values;

    private void OnEnable()
    {
        targetProperty = serializedObject.FindProperty("target");

        modeProperty = serializedObject.FindProperty("registerMode");

        keyProperty = serializedObject.FindProperty("nodeKey");

        //获取RedDotKeys中的所有公共字符串常量
        var fields = typeof(RedDotKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field =>field.IsLiteral && field.FieldType == typeof(string))
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .ToArray();

        //额外预留一个未选择选项
        names = new string[fields.Length + 1];
        values = new string[fields.Length + 1];

        names[0] = "请选择节点";
        values[0] = string.Empty;

        for (int i = 0; i < fields.Length; i++)
        {
            names[i + 1] = fields[i].Name;

            values[i + 1] = (string)fields[i].GetRawConstantValue();
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // 运行期间禁止直接修改注册配置
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            EditorGUILayout.PropertyField(targetProperty);

            EditorGUILayout.PropertyField(modeProperty);

            if (modeProperty.intValue ==(int)RedDotRegister.RegisterMode.Static)
            {
                DrawNodeKey();
            }
            else
            {
                EditorGUILayout.HelpBox("动态模式需要通过SetNodeKey()指定节点。", MessageType.Info);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>
    /// 绘制节点选择下拉列表
    /// </summary>
    private void DrawNodeKey()
    {
        int index = Array.IndexOf(values, keyProperty.stringValue);

        //原本保存的节点不存在
        if (index < 0)
        {
            EditorGUILayout.HelpBox($"原节点已失效，请重新选择。原值为 {keyProperty.stringValue}",MessageType.Warning);
        }
        EditorGUI.BeginChangeCheck();

        int selected = EditorGUILayout.Popup("Node Key", Math.Max(0, index), names);

        if (EditorGUI.EndChangeCheck())
        {
            keyProperty.stringValue = values[selected];
        }
    }
}