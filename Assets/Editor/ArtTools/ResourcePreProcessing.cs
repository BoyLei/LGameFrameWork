#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public class ResourcePreProcessing : EditorWindow
{
    [MenuItem("自动化工具/浮点数点高管/处理浮点数Scale #&C", false, 10)]
    public static void ClearTransformFloat()
    {
        Vector3 localP;
        Vector3 localR;
        Vector3 localS;
        GameObject[] ArtModels = UnityEditor.Selection.gameObjects;
        for (int i = 0; i < ArtModels.Length; i++)
        {
            localS = ArtModels[i].transform.localScale;
            localS.x = (float)Math.Round((double)localS.x, 3);
            localS.y = (float)Math.Round((double)localS.y, 3);
            localS.z = (float)Math.Round((double)localS.z, 3);
            ArtModels[i].transform.localScale = localS;
        }
        // 设置值为脏数据，，编辑器会自己检测一下
        //UnityEditor.EditorUtility.SetDirty(ArtModel);
    }
}
#endif
