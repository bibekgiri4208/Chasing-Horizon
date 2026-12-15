using System;
using UnityEditor;

internal static class EngineAudioAuthoring
{
    internal static void Assign(CarEngineAudio audio, string profileName)
    {
        string path = "Assets/Audio/VehicleEngines/" + profileName + ".asset";
        var profile = AssetDatabase.LoadAssetAtPath<EngineAudioProfile>(path);
        if (profile == null) throw new InvalidOperationException("Missing engine profile: " + path);
        var serialized = new SerializedObject(audio);
        serialized.FindProperty("engineProfile").objectReferenceValue = profile;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
