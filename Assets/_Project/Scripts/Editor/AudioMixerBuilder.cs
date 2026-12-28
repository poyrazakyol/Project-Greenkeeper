using System;
using System.Reflection;
using Greenkeeper.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// Creates GK_Mixer (M.10c): Master with Music, Effects, Ambience and
    /// Interface under it, one exposed volume each. Unity has no public API
    /// for building a mixer, so this drives the editor's own classes; a
    /// missing member throws with its name. Create-if-missing: afterwards the
    /// asset is the authority and may be edited by hand.
    /// </summary>
    public static class AudioMixerBuilder
    {
        public const string MixerPath = "Assets/_Project/Audio/GK_Mixer.mixer";
        public const string EffectsGroup = "Effects";
        public const string InterfaceGroup = "Interface";
        public const string AmbienceGroup = "Ambience";

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static AudioMixer Ensure()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (existing != null)
            {
                return existing;
            }
            try
            {
                return Create();
            }
            catch
            {
                // A half-built file would pass for a finished one next time.
                AssetDatabase.DeleteAsset(MixerPath);
                throw;
            }
        }

        private static AudioMixer Create()
        {
            object mixer = Call(TypeOf("AudioMixerController"), null, "CreateMixerControllerAtPath", MixerPath);
            object master = Get(mixer, "masterGroup");
            Expose(mixer, master, AudioSettingsApplier.Master);
            Add(mixer, master, "Music", AudioSettingsApplier.Music);
            Add(mixer, master, EffectsGroup, AudioSettingsApplier.Effects);
            Add(mixer, master, AmbienceGroup, AudioSettingsApplier.Ambience);
            Add(mixer, master, InterfaceGroup, AudioSettingsApplier.Interface);
            ShowAllGroups(mixer);
            EditorUtility.SetDirty((UnityEngine.Object)mixer);
            AssetDatabase.SaveAssets();
            Debug.Log("[Greenkeeper] Audio mixer created at " + MixerPath);
            return (AudioMixer)mixer;
        }

        public static AudioMixerGroup Group(string name)
        {
            foreach (AudioMixerGroup group in Ensure().FindMatchingGroups(name))
            {
                if (group.name == name)
                {
                    return group;
                }
            }
            throw new InvalidOperationException($"Mixer group '{name}' missing in {MixerPath}.");
        }

        private static void Add(object mixer, object master, string name, string parameter)
        {
            object group = Call(mixer.GetType(), mixer, "CreateNewGroup", name, false);
            Call(mixer.GetType(), mixer, "AddChildToParent", group, master);
            Expose(mixer, group, parameter);
        }

        /// <summary>The view the Audio Mixer window opens with; without one it lists no groups.</summary>
        private static void ShowAllGroups(object mixer)
        {
            var groups = (System.Collections.IList)Call(mixer.GetType(), mixer, "GetAllAudioGroupsSlow");
            Type viewType = TypeOf("MixerGroupView");
            FieldInfo guids = viewType.GetField("guids", Any) ?? throw new MissingFieldException(viewType.Name, "guids");
            Array ids = Array.CreateInstance(guids.FieldType.GetElementType(), groups.Count);
            for (int i = 0; i < groups.Count; i++)
            {
                ids.SetValue(Get(groups[i], "groupID"), i);
            }
            object view = Activator.CreateInstance(viewType);
            guids.SetValue(view, ids);
            viewType.GetField("name", Any).SetValue(view, "All");
            Array views = Array.CreateInstance(viewType, 1);
            views.SetValue(view, 0);
            mixer.GetType().GetProperty("views", Any).SetValue(mixer, views);
        }

        private static void Expose(object mixer, object group, string parameter)
        {
            object guid = Call(group.GetType(), group, "GetGUIDForVolume");
            object path = Activator.CreateInstance(TypeOf("AudioGroupParameterPath"), Any, null, new[] { group, guid }, null);
            Call(mixer.GetType(), mixer, "AddExposedParameter", path);

            PropertyInfo property = mixer.GetType().GetProperty("exposedParameters", Any);
            var list = (Array)property.GetValue(mixer);
            for (int i = 0; i < list.Length; i++)
            {
                object entry = list.GetValue(i);
                if (entry.GetType().GetField("guid", Any).GetValue(entry).Equals(guid))
                {
                    entry.GetType().GetField("name", Any).SetValue(entry, parameter);
                    list.SetValue(entry, i);
                }
            }
            property.SetValue(mixer, list);
        }

        private static Type TypeOf(string name) =>
            typeof(Editor).Assembly.GetType("UnityEditor.Audio." + name) ?? throw new MissingMemberException("UnityEditor.Audio", name);

        private static object Get(object target, string property) =>
            (target.GetType().GetProperty(property, Any) ?? throw new MissingMemberException(target.GetType().Name, property)).GetValue(target);

        private static object Call(Type type, object target, string method, params object[] args) =>
            (type.GetMethod(method, Any) ?? throw new MissingMethodException(type.Name, method)).Invoke(target, args);
    }
}
