namespace Nekuzaky.Strata
{
    /// <summary>
    /// An asynchronous load or unload started by an <see cref="ISceneBackend"/>.
    /// </summary>
    public interface ISceneHandle
    {
        bool IsDone { get; }

        float Progress { get; }
    }

    /// <summary>
    /// What Strata uses to load and unload scenes. The default backend wraps <c>SceneManager</c>; implement
    /// this to load scenes from Addressables or asset bundles, and install it with <see cref="Strata.SetBackend"/>.
    /// </summary>
    public interface ISceneBackend
    {
        /// <summary>Scenes loaded right now, all sources included. Strata never unloads the last one.</summary>
        int LoadedSceneCount { get; }

        bool IsLoaded(string path);

        /// <summary>Starts loading a scene additively. Returns null if the scene cannot be loaded.</summary>
        ISceneHandle Load(string path);

        /// <summary>Starts unloading a scene. Returns null if the scene is not loaded.</summary>
        ISceneHandle Unload(string path);

        bool SetActive(string path);

        /// <summary>Starts releasing assets nothing references any more. May return null.</summary>
        ISceneHandle UnloadUnusedAssets();
    }
}
