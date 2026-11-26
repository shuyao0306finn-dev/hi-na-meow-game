using System.Collections.Generic;
using UnityEngine;

namespace MeowKitchen
{
    /// <summary>
    /// D1→T1 动作资源接收器。挂在角色或特效预制体上，由主代理每帧调用 Apply(state)。
    ///
    /// 硬边界：只消费 M3BusinessVisualState，不读 Input，不持有 KitchenModel，不推进计时，
    /// 不扣款扣料，不完成订单，不发业务事件，也不接音频（D5 另行实现）。
    /// 暂停只冻结本组件拖入的 Animator 与 ParticleSystem，不改 Time.timeScale 或 UI 动画。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class M3BusinessVisualReceiver : MonoBehaviour
    {
        [Header("Animator（一个 Receiver 只控制这一个；不要拖 UI 动画）")]
        [SerializeField] Animator targetAnimator;

        [Header("Animator Bool 参数名（留空或参数不存在则不写）")]
        [SerializeField] string pausedParameter = "Paused";
        [SerializeField] string movingParameter = "Moving";
        [SerializeField] string workingParameter = "Working";
        [SerializeField] string washingParameter = "Washing";
        [SerializeField] string bakingParameter = "Baking";
        [SerializeField] string onFireParameter = "OnFire";
        [SerializeField] string extinguishingParameter = "Extinguishing";

        [Header("Animator Float 参数名（PanStage 也写 Float；留空或参数不存在则不写）")]
        [SerializeField] string workProgressParameter = "WorkProgress";
        [SerializeField] string washProgressParameter = "WashProgress";
        [SerializeField] string bakeProgressParameter = "BakeProgress";
        [SerializeField] string panStageParameter = "PanStage";

        [Header("粒子通道（未拖入的通道不管；Play On Awake 请关闭）")]
        [SerializeField] ParticleSystem[] workingParticles = null;
        [SerializeField] ParticleSystem[] washingParticles = null;
        [SerializeField] ParticleSystem[] bakingParticles = null;
        [SerializeField] ParticleSystem[] burntParticles = null;
        [SerializeField] ParticleSystem[] onFireParticles = null;
        [SerializeField] ParticleSystem[] extinguishingParticles = null;

        readonly Dictionary<int, AnimatorControllerParameterType> animatorParameters =
            new Dictionary<int, AnimatorControllerParameterType>();
        RuntimeAnimatorController cachedController;
        int cachedParameterCount = -1;
        bool parametersDirty = true;
        bool speedFrozen;
        float savedSpeed;

        void OnEnable()
        {
            ResetPresentation();
        }

        void OnDisable()
        {
            ResetPresentation();
        }

        void OnDestroy()
        {
            RestoreAnimatorSpeed();
        }

        void OnValidate()
        {
            parametersDirty = true;
        }

        /// <summary>
        /// 主代理每帧调用。暂停帧也要调用，参数照常写入，Animator 速度与粒子位置在此冻结。
        /// </summary>
        public void Apply(M3BusinessVisualState state)
        {
            if (!isActiveAndEnabled) return;
            if (targetAnimator == null) targetAnimator = GetComponent<Animator>();

            if (targetAnimator == null)
            {
                RestoreAnimatorSpeed();
                ApplyParticles(state);
                return;
            }

            if (parametersDirty ||
                targetAnimator.runtimeAnimatorController != cachedController ||
                targetAnimator.parameterCount != cachedParameterCount)
                RefreshAnimatorParameters();

            SetBool(pausedParameter, state.Paused);
            SetBool(movingParameter, state.Moving);
            SetBool(workingParameter, state.Working);
            SetBool(washingParameter, state.Washing);
            SetBool(bakingParameter, state.Baking);
            SetBool(onFireParameter, state.OnFire);
            SetBool(extinguishingParameter, state.Extinguishing);

            SetFloat(workProgressParameter, state.WorkProgress);
            SetFloat(washProgressParameter, state.WashProgress);
            SetFloat(bakeProgressParameter, state.BakeProgress);
            SetFloat(panStageParameter, state.PanStage);

            if (state.Paused)
            {
                if (!speedFrozen)
                {
                    savedSpeed = targetAnimator.speed;
                    speedFrozen = true;
                }
                targetAnimator.speed = 0f;
            }
            else
            {
                RestoreAnimatorSpeed();
            }

            ApplyParticles(state);
        }

        /// <summary>
        /// 清掉本 Receiver 写过的 Animator 状态/进度、恢复冻结前的 Animator 速度并停止粒子。
        /// OnDisable、OnEnable 与 D3 的正式轮重开都复用它；组件本身不会被禁用。
        /// </summary>
        public void ResetPresentation()
        {
            if (targetAnimator == null) targetAnimator = GetComponent<Animator>();
            if (targetAnimator != null)
            {
                if (parametersDirty ||
                    targetAnimator.runtimeAnimatorController != cachedController ||
                    targetAnimator.parameterCount != cachedParameterCount)
                    RefreshAnimatorParameters();

                ResetAnimatorParameters();
            }

            RestoreAnimatorSpeed();
            StopAllParticles();
            animatorParameters.Clear();
            cachedController = null;
            cachedParameterCount = -1;
            parametersDirty = true;
        }

        void RefreshAnimatorParameters()
        {
            animatorParameters.Clear();
            cachedController = null;
            cachedParameterCount = -1;
            parametersDirty = false;
            if (targetAnimator == null) return;

            cachedController = targetAnimator.runtimeAnimatorController;
            AnimatorControllerParameter[] parameters = targetAnimator.parameters;
            cachedParameterCount = parameters.Length;
            for (int i = 0; i < parameters.Length; i++)
            {
                AnimatorControllerParameter parameter = parameters[i];
                if (string.IsNullOrEmpty(parameter.name)) continue;
                animatorParameters[parameter.nameHash] = parameter.type;
            }
        }

        void ResetAnimatorParameters()
        {
            SetBool(pausedParameter, false);
            SetBool(movingParameter, false);
            SetBool(workingParameter, false);
            SetBool(washingParameter, false);
            SetBool(bakingParameter, false);
            SetBool(onFireParameter, false);
            SetBool(extinguishingParameter, false);

            SetFloat(workProgressParameter, 0f);
            SetFloat(washProgressParameter, 0f);
            SetFloat(bakeProgressParameter, 0f);
            SetFloat(panStageParameter, 0f);
        }

        void SetBool(string name, bool value)
        {
            if (string.IsNullOrEmpty(name)) return;
            int hash = Animator.StringToHash(name);
            AnimatorControllerParameterType type;
            if (animatorParameters.TryGetValue(hash, out type) && type == AnimatorControllerParameterType.Bool)
                targetAnimator.SetBool(hash, value);
        }

        void SetFloat(string name, float value)
        {
            if (string.IsNullOrEmpty(name)) return;
            int hash = Animator.StringToHash(name);
            AnimatorControllerParameterType type;
            if (animatorParameters.TryGetValue(hash, out type) && type == AnimatorControllerParameterType.Float)
                targetAnimator.SetFloat(hash, value);
        }

        void RestoreAnimatorSpeed()
        {
            if (!speedFrozen) return;
            speedFrozen = false;
            if (targetAnimator != null) targetAnimator.speed = savedSpeed;
        }

        void ApplyParticles(M3BusinessVisualState state)
        {
            DriveChannel(workingParticles, state);
            DriveChannel(washingParticles, state);
            DriveChannel(bakingParticles, state);
            DriveChannel(burntParticles, state);
            DriveChannel(onFireParticles, state);
            DriveChannel(extinguishingParticles, state);
        }

        void DriveChannel(ParticleSystem[] systems, M3BusinessVisualState state)
        {
            if (systems == null) return;
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem particles = systems[i];
                if (particles == null) continue;
                DriveParticles(particles, WantsParticles(particles, state), state.Paused);
            }
        }

        bool WantsParticles(ParticleSystem particles, M3BusinessVisualState state)
        {
            return (state.Working && Contains(workingParticles, particles))
                || (state.Washing && Contains(washingParticles, particles))
                || (state.Baking && Contains(bakingParticles, particles))
                || (state.Baking && state.PanStage >= 3 && Contains(burntParticles, particles))
                || (state.OnFire && Contains(onFireParticles, particles))
                || (state.Extinguishing && Contains(extinguishingParticles, particles));
        }

        static bool Contains(ParticleSystem[] systems, ParticleSystem particles)
        {
            if (systems == null) return false;
            for (int i = 0; i < systems.Length; i++)
                if (systems[i] == particles) return true;
            return false;
        }

        static void DriveParticles(ParticleSystem particles, bool wanted, bool paused)
        {
            if (wanted && !paused)
            {
                if (particles.isPaused)
                {
                    float resumeTime = particles.time;
                    particles.Play(true);
                    // 2022.3 没有 Resume；Play 会续播已暂停系统。若运行时代码路径改变了相位，退回暂停点。
                    if (Mathf.Abs(particles.time - resumeTime) > 0.0001f)
                        particles.time = resumeTime;
                }
                else if (!particles.isPlaying)
                {
                    particles.Play(true);
                }
                return;
            }

            if (wanted)
            {
                if (particles.isPlaying && !particles.isPaused) particles.Pause(true);
                return;
            }

            if (particles.isPlaying || particles.isPaused || particles.particleCount > 0)
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void StopAllParticles()
        {
            StopParticles(workingParticles);
            StopParticles(washingParticles);
            StopParticles(bakingParticles);
            StopParticles(burntParticles);
            StopParticles(onFireParticles);
            StopParticles(extinguishingParticles);
        }

        static void StopParticles(ParticleSystem[] systems)
        {
            if (systems == null) return;
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem particles = systems[i];
                if (particles != null)
                    particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}