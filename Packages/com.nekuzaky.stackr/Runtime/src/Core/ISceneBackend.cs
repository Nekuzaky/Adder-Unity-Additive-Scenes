namespace Nekuzaky.Stackr
{
    /// <summary>
    /// An asynchronous load or unload started by an <see cref="ISceneBackend"/>.
    /// </summary>
    public interface ISceneHandle
    {
        /// <summary>True once the load or unload is over.</summary>
        bool IsDone { get; }

        /// <summary>From 0 to 1.</summary>
        float Progress { get; }
    }

    /// <summary>A load started without activation: it stops when the scene is in memory, until <see cref="Activate"/>.</summary>
    public interface IPreloadHandle : ISceneHandle
    {
        /// <summary>True once the scene is in memory and waits for activation.</summary>
        bool IsReady { get; }

        /// <summary>Lets the scene finish: its objects are created and it becomes loaded.</summary>
        void Activate();
    }

    /// <summary>
    /// What Stackr uses to load and unload scenes. The default backend wraps <c>SceneManager</c>; implement
    /// this to load scenes from Addressables or asset bundles, and install it with <see cref="Stackr.SetBackend"/>.
    /// </summary>
    public interface ISceneBackend
    {
        /// <summary>Scenes loaded right now, all sources included. Stackr never unloads the last one.</summary>
        int LoadedSceneCount { get; }

        /// <summary>True if the scene is loaded.</summary>
        bool IsLoaded(string path);

        /// <summary>Starts loading a scene additively. Returns null if the scene cannot be loaded.</summary>
        ISceneHandle Load(string path);

        /// <summary>Starts unloading a scene. Returns null if the scene is not loaded.</summary>
        ISceneHandle Unload(string path);

        /// <summary>Makes the scene active. Returns false if it cannot.</summary>
        bool SetActive(string path);

        /// <summary>Starts releasing assets nothing references any more. May return null.</summary>
        ISceneHandle UnloadUnusedAssets();
    }

    /// <summary>A backend that can preload scenes (load them without activating them). Backends without it load preloaded scenes fully.</summary>
    public interface IPreloadSceneBackend : ISceneBackend
    {
        /// <summary>Starts loading a scene additively, stopping before activation. Returns null if the scene cannot be loaded.</summary>
        IPreloadHandle Preload(string path);
    }
}
