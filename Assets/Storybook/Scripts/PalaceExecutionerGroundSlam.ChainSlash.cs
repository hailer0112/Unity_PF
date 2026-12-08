using UnityEngine;

namespace Storybook
{
    public sealed partial class PalaceExecutionerGroundSlam
    {
        [SerializeField, Min(.01f)] float chainUseDistance = 2.5f;
        [SerializeField, Min(.01f)] float chainWindup = .8f, chainInterval = .5f;
        [SerializeField, Range(1f, 180f)] float chainArc = 120f;
        [SerializeField, Min(.01f)] float chainSweepReach = 2.5f;
        [SerializeField, Min(.01f)] float chainSmashWidth = 2f, chainSmashLength = 2.5f;
        [SerializeField, Min(0f)] float chainFirstDamage = 10f, chainSecondDamage = 10f, chainFinalDamage = 20f;
        [SerializeField, Min(0f)] float chainRecovery = 1f, chainCooldown = 7f;

        bool chaining;
        int chainHit;
        float chainElapsed, chainCooldownLeft;
        Vector3 chainOrigin, chainDirection, chainRight;

        void StartChain(Vector3 offset)
        {
            EnsureEffects();
            chaining = true;
            chainHit = 0;
            chainElapsed = 0f;
            chainOrigin = transform.position;
            chainDirection = offset.sqrMagnitude > .000001f ? offset.normalized : Vector3.back;
            chainRight = Vector3.Cross(Vector3.up, chainDirection);
            visual.ShowChain(chainDirection, 0);
            vfx.Prepare(chainOrigin, chainDirection, visual.BodyMaterial);
            ShowChainWarning();
        }

        void ShowChainWarning()
        {
            Vector3 ground = chainOrigin + Vector3.up * .025f;
            outline.enabled = true;
            if (chainHit == 2)
            {
                outline.positionCount = 4;
                Vector3 edge = chainRight * (chainSmashWidth * .5f);
                Vector3 end = ground + chainDirection * chainSmashLength;
                outline.SetPosition(0, ground - edge);
                outline.SetPosition(1, ground + edge);
                outline.SetPosition(2, end + edge);
                outline.SetPosition(3, end - edge);
                warning.Begin(ground, chainDirection, chainSmashWidth, chainSmashLength);
                return;
            }

            outline.positionCount = 34;
            outline.SetPosition(0, ground);
            for (int i = 0; i <= 32; i++)
                outline.SetPosition(i + 1, ground + Quaternion.AngleAxis(chainArc * (i / 32f - .5f), Vector3.up)
                    * chainDirection * chainSweepReach);
            warning.BeginSector(ground, chainDirection, chainSweepReach, chainArc);
        }

        void TickChain(float dt)
        {
            chainElapsed += dt;
            if (chainHit < 3)
            {
                float wait = chainHit == 0 ? chainWindup : chainInterval;
                if (chainElapsed < wait)
                {
                    float progress = chainElapsed / wait;
                    warning.SetProgress(progress);
                    if (chainHit == 0) visual.ShowChain(Vector3.zero, Mathf.Min(2, (int)(progress * 3f)));
                    else if (chainHit == 2 && progress >= .45f) visual.ShowChain(Vector3.zero, 5);
                    return;
                }

                warning.Hide();
                int hit = chainHit++;
                chainElapsed = 0f;
                visual.ShowChain(Vector3.zero, hit == 2 ? 6 : 3 + hit);
                ChainImpact(hit);
                // Keep this strike visible for the render frame before beginning the next telegraph.
                if (chainHit < 3 && !target.IsDead) ShowChainWarning();
                return;
            }

            if (chainElapsed >= .15f) visual.ShowChain(Vector3.zero, 7);
            if (chainElapsed < chainRecovery) return;
            CancelChain();
            chainCooldownLeft = chainCooldown;
        }

        void ChainImpact(int hit)
        {
            Vector3 offset = target.transform.position - chainOrigin;
            offset.y = 0f;
            GameAudio.Play(hit == 2 ? Sfx.ExecutionerSlam : Sfx.ExecutionerSlash);
            if (hit == 2)
            {
                // Visuals cover the same rectangle as the damage check below.
                Vector3 contact = chainOrigin + chainDirection * (chainSmashLength * .5f);
                vfx.BeginSlash(chainOrigin, chainDirection, .14f, chainSmashLength);
                vfx.SmashBand(chainOrigin, chainDirection, chainSmashWidth, chainSmashLength, .26f);
                vfx.Impact(contact, chainDirection);
                float forward = Vector3.Dot(offset, chainDirection);
                if (forward >= 0f && forward <= chainSmashLength &&
                    Mathf.Abs(Vector3.Dot(offset, chainRight)) <= chainSmashWidth * .5f)
                    target.TryTakeDamage(chainFinalDamage);
                return;
            }

            vfx.BeginChainSweep(chainOrigin, chainDirection, chainArc, chainSweepReach, hit == 1, chainInterval);
            if (offset.sqrMagnitude <= chainSweepReach * chainSweepReach &&
                (offset.sqrMagnitude <= .000001f || Vector3.Angle(chainDirection, offset) <= chainArc * .5f))
                target.TryTakeDamage(hit == 0 ? chainFirstDamage : chainSecondDamage);
        }

        void CancelChain()
        {
            if (!chaining) return;
            chaining = false;
            if (warning != null) warning.Hide();
            outline.positionCount = 34;
            visual.EndHuntPose();
        }
    }
}