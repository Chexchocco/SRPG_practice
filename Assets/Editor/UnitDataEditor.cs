using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(UnitData))]
public class UnitDataEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // 주의: [field: SerializeField] 프로퍼티는 컴파일러가 이름을 <변수명>k__BackingField 로 만듦
        SerializedProperty isProtagonistProp = serializedObject.FindProperty("<isProtagonist>k__BackingField");
        SerializedProperty maxProp = serializedObject.FindProperty("<baseMaxForesight>k__BackingField");
        SerializedProperty regenProp = serializedObject.FindProperty("<foresightRegen>k__BackingField");

        // 예측력 수치 2개를 제외한 나머지 인스펙터 항목 먼저 그리기
        DrawPropertiesExcluding(serializedObject,
            "m_Script",
            "<baseMaxForesight>k__BackingField",
            "<foresightRegen>k__BackingField");

        // isProtagonist 체크박스가 켜졌을 때만 아래에 추가 표시
        if (isProtagonistProp != null && isProtagonistProp.boolValue)
        {
            EditorGUILayout.Space();
            EditorGUILayout.PropertyField(maxProp, new GUIContent("Base Max Foresight"));
            EditorGUILayout.PropertyField(regenProp, new GUIContent("Foresight Regen"));
        }

        serializedObject.ApplyModifiedProperties();
    }
}