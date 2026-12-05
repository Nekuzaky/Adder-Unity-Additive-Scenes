using System;

namespace Nekuzaky.Stackr
{
    public static partial class Stackr
    {
        #region Main API

        /// <summary>
        /// Fades out, replaces every non-persistent set with <paramref name="to"/> (showing the Loading Screen if the
        /// transition asks for it), then fades back in. A null transition uses the default of Project Settings > Stackr.
        /// </summary>
        public static TransitionOperation SwitchTo(SceneSet to, StackrTransition transition) => Transition(transition, () => SwitchTo(to));

        /// <summary>Fades out, loads the set, then fades back in.</summary>
        public static TransitionOperation Load(SceneSet set, StackrTransition transition) => Transition(transition, () => Load(set));

        /// <summary>Wraps any request in a transition: <paramref name="request"/> runs once the screen is covered.</summary>
        public static TransitionOperation Transition(StackrTransition transition, Func<StackrOperation> request)
        {
            EnsureStarted();
            return TransitionPlayer.Play(transition, request);
        }

        /// <summary>True while a transition plays.</summary>
        public static bool IsTransitioning => TransitionPlayer.Current != null;

        #endregion
    }
}
