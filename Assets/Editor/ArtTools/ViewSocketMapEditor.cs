using LGame.Game.Views;
using UnityEditor;
using UnityEngine;

namespace LGame.Game.Editor
{
    /// <summary>按 Stars 模型导出的挂点约定重建当前模型的挂点表和高度。</summary>
    [CustomEditor(typeof(ViewSocketMap))]
    internal sealed class ViewSocketMapEditor : UnityEditor.Editor
    {
        private const string MenuPath = "Tools/Art/BindDummy";

        private static readonly string[] SocketNames =
        {
            "Hurt_D", "BackWeapon_D", "Wing_D", "HandWeapon_D_L", "HandWeapon_D_R",
            "WeaponRoot_D_L", "WeaponRoot_D_R", "WeaponHurt_D_R", "WeaponHurt_D_L",
            "Root_D", "Top_D", "Foot_D_R", "Foot_D_L", "UnitInfo_D", "Bip001",
            "Mouth_D", "Mouth_D02", "Mouth_D03"
        };

        [MenuItem(MenuPath, true)]
        private static bool CanBindSelection()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode
                && Selection.gameObjects.Length == 1 && !EditorUtility.IsPersistent(Selection.activeGameObject);
        }

        [MenuItem(MenuPath)]
        private static void BindSelection()
        {
            BindDummy(Selection.activeGameObject);
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox("按模型骨架重建全部挂点，覆盖已有映射。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(target)))
            {
                if (GUILayout.Button("BindDummy"))
                {
                    BindDummy(((ViewSocketMap)target).gameObject);
                }
            }
        }

        /// <summary>只读取模型直属 Root 的子树。没有 Root 时仅登记模型自身。</summary>
        private static void BindDummy(GameObject model)
        {
            Undo.SetCurrentGroupName("BindDummy");
            ViewSocketMap map = model.GetComponent<ViewSocketMap>();
            if (map == null)
            {
                map = Undo.AddComponent<ViewSocketMap>(model);
            }

            using var data = new SerializedObject(map);
            SerializedProperty sockets = data.FindProperty("sockets");
            sockets.ClearArray();

            void AddSocket(string id, Transform point)
            {
                int index = sockets.arraySize;
                sockets.arraySize = index + 1;
                SerializedProperty socket = sockets.GetArrayElementAtIndex(index);
                socket.FindPropertyRelative("id").stringValue = id;
                socket.FindPropertyRelative("target").objectReferenceValue = point;
            }

            Transform root = model.transform.Find("Root");
            AddSocket("Root", root != null ? root : model.transform);
            if (root != null)
            {
                foreach (string name in SocketNames)
                {
                    Transform point = FindFirst(root, name);
                    if (point == null)
                    {
                        continue;
                    }

                    AddSocket(name, point);
                    if (name == "Top_D")
                    {
                        data.FindProperty("modelHeight").floatValue = point.position.y - root.position.y;
                    }
                }
            }

            data.ApplyModifiedProperties();
        }

        /// <summary>按兄弟节点顺序先查节点再查子树，重名取深度优先的首个。</summary>
        private static Transform FindFirst(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name)
                {
                    return child;
                }

                Transform match = FindFirst(child, name);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }
    }
}
