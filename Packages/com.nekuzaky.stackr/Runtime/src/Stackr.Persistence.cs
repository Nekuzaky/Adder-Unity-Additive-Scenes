namespace Nekuzaky.Stackr
{
    public static partial class Stackr
    {
        #region Public

        /// <summary>
        /// What changed in the world and survives streaming: the state of every <see cref="PersistentObject"/> whose
        /// scene was unloaded, the objects destroyed during play, and your own values by key. In memory only: write it
        /// to a save file with <see cref="CaptureWorldState"/>.
        /// </summary>
        public static WorldState WorldState => WorldPersistence.State;

        #endregion


        #region Main API

        /// <summary>
        /// Stores the state of every <see cref="PersistentObject"/> in the loaded scenes, then returns the whole world
        /// state as JSON, for a save file next to <see cref="StackrState"/>.
        /// </summary>
        public static string CaptureWorldState()
        {
            WorldPersistence.CaptureLoadedScenes();
            return WorldPersistence.State.ToJson();
        }

        /// <summary>
        /// Replaces the world state with one written by <see cref="CaptureWorldState"/> and applies it to the persistent
        /// objects of the loaded scenes at once; scenes loaded later pick it up as they load. Call it before
        /// <see cref="RestoreState"/>: an object destroyed by the previous state cannot come back once its scene loaded.
        /// </summary>
        public static void RestoreWorldState(string json)
        {
            WorldPersistence.State.FromJson(json);
            WorldPersistence.RestoreLoadedScenes();
        }

        #endregion
    }
}
