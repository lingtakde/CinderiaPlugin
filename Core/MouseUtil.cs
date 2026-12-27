using Rogue;
using UnityEngine;

namespace CinderiaPlugin.Core;

internal static class MouseUtil
{
    public static bool TryGetGroundPosition(out Vector3 position)
    {
        position = default;
        var game = Rogue.Game.Inst;
        if (!game || !game.mainCamera)
        {
            return false;
        }

        position = RayCastUtils.GetMousePosInGround();
        return true;
    }
}
