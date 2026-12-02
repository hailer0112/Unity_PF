using UnityEngine;

namespace Storybook
{
    internal static class CameraRelativeFacing
    {
        internal enum Direction { Front, Back, Left, Right }

        internal static Direction Resolve(Vector3 travel, Camera view, Direction previous, bool stabilizeDiagonal)
        {
            if (travel.sqrMagnitude < 1e-8f) return previous;
            Vector3 right = view != null ? view.transform.right : Vector3.right;
            Vector3 forward = view != null
                ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized
                : Vector3.forward;
            float x = Vector3.Dot(travel, right);
            float z = Vector3.Dot(travel, forward);
            bool horizontal = Mathf.Abs(x) > Mathf.Abs(z);
            if (stabilizeDiagonal && Mathf.Abs(Mathf.Abs(x) - Mathf.Abs(z)) < travel.magnitude * .12f)
                horizontal = previous is Direction.Left or Direction.Right;
            return horizontal ? (x < 0f ? Direction.Left : Direction.Right) :
                (z < 0f ? Direction.Front : Direction.Back);
        }
    }
}
