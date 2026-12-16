using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ShieldBlockout))]
public class ShieldBlockoutEditor : Editor
{
    ShieldBlockout Shield => (ShieldBlockout)target;
    double last;

    void OnEnable()
    {
        EditorApplication.update += Tick;
        last = EditorApplication.timeSinceStartup;
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        if (!target || Application.isPlaying || !Shield.isActiveAndEnabled) return;
        Shield.Playing = false;
        Shield.Sample(Shield.CircleStart + .32f * Shield.circleDuration);
    }

    void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        float dt = (float)(now - last);
        last = now;
        if (!target || !Shield.Playing || !Shield.isActiveAndEnabled) return;
        if (!Application.isPlaying)
        {
            Shield.Advance(Mathf.Min(dt, .1f));
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
        Repaint();
    }

    public override void OnInspectorGUI()
    {
        var fx = Shield;
        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        DrawPropertiesExcluding(serializedObject, "m_Script", "mainShield", "secondaryShield",
                                "groundLight", "flash", "glints", "sparks", "shards");
        bool changed = EditorGUI.EndChangeCheck();
        serializedObject.ApplyModifiedProperties();
        if (changed)
        {
            fx.Sample(fx.TimeInCycle);
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
        float time = fx.TimeInCycle;
        string phase = time < fx.startDelay ? "Delay" : time < fx.CircleStart ? "Start" :
            time < fx.ExplosionStart ? "Circle" : time < fx.Duration ? "Explosion" : "Gap";
        EditorGUILayout.LabelField(phase, $"{time:0.00} / {fx.Cycle:0.00} s");
        EditorGUI.BeginChangeCheck();
        float next = EditorGUILayout.Slider(time, 0, fx.Cycle);
        if (EditorGUI.EndChangeCheck()) Seek(next);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(fx.Playing ? "Pause" : "Play"))
            {
                if (!fx.Playing && time >= fx.Duration) fx.Restart();
                else fx.Playing = !fx.Playing;
            }
            if (GUILayout.Button("Restart")) fx.Restart();
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Flash")) Seek(fx.startDelay + .19f * fx.startDuration);
            if (GUILayout.Button("Circle")) Seek(fx.CircleStart + .32f * fx.circleDuration);
            if (GUILayout.Button("Overload")) Seek(fx.ExplosionStart + .12f * fx.explosionDuration);
            if (GUILayout.Button("Shards")) Seek(fx.ExplosionStart + .31f * fx.explosionDuration);
        }
        EditorGUILayout.Space();
        if (EditorGUILayout.Foldout(SessionState.GetBool("Shield.ShowLayers", false), "Layer references", true))
        {
            SessionState.SetBool("Shield.ShowLayers", true);
            foreach (var field in new[]{"mainShield","secondaryShield","groundLight","flash","glints","sparks","shards"})
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field));
            serializedObject.ApplyModifiedProperties();
        }
        else SessionState.SetBool("Shield.ShowLayers", false);
    }

    void Seek(float seconds)
    {
        Shield.Playing = false;
        Shield.Sample(seconds);
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();
    }
}
