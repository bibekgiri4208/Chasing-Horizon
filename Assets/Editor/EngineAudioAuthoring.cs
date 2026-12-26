using System;
using UnityEditor;
using UnityEngine;

internal static class EngineAudioAuthoring
{
    internal static void Assign(CarEngineAudio audio, string profileName)
    {
        string bank = profileName switch
        {
            "BmwM3" or "Skyline" or "Syclone" or "Wrangler" => "Procar",
            "Porsche911" or "DodgeViper" => "Ferr_458",
            _ => "BAC_Mono"
        };
        string path = $"Assets/Audio/Engine Audio Simulation/{bank}.asset";
        var profile = AssetDatabase.LoadAssetAtPath<EngineSimulationProfile>(path);
        if (profile == null) throw new InvalidOperationException("Missing engine profile: " + path);
        var serialized = new SerializedObject(audio);
        serialized.FindProperty("engineProfile").objectReferenceValue = profile;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // Model rebuilds copy the template's controller as well as its audio.
        // Restore the destination's hand-tuned gearbox before saving over it.
        string prefabName = profileName switch
        {
            "BmwM3" => "BMW M3", "LancerEvo" => "Lancer_Evo", "Porsche911" => "Porsche 911",
            "DodgeViper" => "Dodge Viper", "RedCoupe" => "Red Coupe", _ => profileName
        };
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefab/Cars/{prefabName}.prefab");
        if (!existing || !existing.TryGetComponent(out ArcadeCarController original)) return;
        var source = new SerializedObject(original);
        var destination = new SerializedObject(audio.GetComponent<ArcadeCarController>());
        destination.CopyFromSerializedProperty(source.FindProperty("topSpeed"));
        destination.CopyFromSerializedProperty(source.FindProperty("drivetrain"));
        destination.ApplyModifiedPropertiesWithoutUndo();
    }
}
