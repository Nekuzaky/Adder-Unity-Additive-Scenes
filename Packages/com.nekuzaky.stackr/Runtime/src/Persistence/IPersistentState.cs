namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Implement it on a MonoBehaviour next to a <see cref="PersistentObject"/> to keep your own state while its scene
    /// streams out and back in: a door's open state, a chest's content, an enemy's health.
    /// <see cref="CaptureState"/> runs right before the scene unloads; <see cref="RestoreState"/> runs when the scene
    /// loads again, after Awake and before Start.
    /// <code>
    /// public string CaptureState() => JsonUtility.ToJson(new DoorState { m_open = _open });
    /// public void RestoreState(string state) => SetOpen(JsonUtility.FromJson&lt;DoorState&gt;(state).m_open);
    /// </code>
    /// </summary>
    public interface IPersistentState
    {
        #region Main API

        /// <summary>Returns the state to keep, as text (JSON with JsonUtility is a good fit). Null keeps nothing.</summary>
        string CaptureState();

        /// <summary>Applies a state returned by <see cref="CaptureState"/>.</summary>
        void RestoreState(string state);

        #endregion
    }
}
