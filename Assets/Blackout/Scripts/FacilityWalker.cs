using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Blackout
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FacilityWalker : MonoBehaviour
    {
        public Transform eyes;
        public float walkSpeed = 3.2f;
        public const string Pref = "Blackout.v1.";
        public static readonly string[] Labels = { "Move forward", "Move backward", "Move left", "Move right", "Jump", "Sprint" };
        static readonly string[] Parts = { "Up", "Down", "Left", "Right" };
        static readonly Key[] Defaults = { Key.W, Key.S, Key.A, Key.D, Key.Space, Key.LeftShift };
        readonly Key[] keys = new Key[6];
        readonly InputAction move = new InputAction("Walk", InputActionType.Value);
        readonly InputAction jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        readonly InputAction sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        CharacterController motor;
        public AudioClip[] bootSteps;
        AudioSource footsteps;
        float strideDistance;
        int nextBoot;
        Camera view;
        float restingFov;
        Vector3 horizontalVelocity;
        ColorAdjustments exposure;
        VolumeProfile runtimeProfile;
        float pitch, vertical, priorTime = 1;
        int resumeFrame;
        public bool Paused { get; private set; }
        public float Sensitivity { get; private set; }
        public bool Invert { get; private set; }
        public int Brightness { get; private set; }

        void Awake()
        {
            motor = GetComponent<CharacterController>();
            footsteps = GetComponent<AudioSource>();
            view=eyes.GetComponent<Camera>();restingFov=view.fieldOfView;
            move.AddCompositeBinding("2DVector").With("Up","<Keyboard>/w").With("Down","<Keyboard>/s")
                .With("Left","<Keyboard>/a").With("Right","<Keyboard>/d");
            ReadControls();
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000;
            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            runtimeProfile.name = "Display exposure (session)";
            volume.sharedProfile = runtimeProfile;
            exposure = runtimeProfile.Add<ColorAdjustments>();
            SetBrightness(PlayerPrefs.GetInt(Pref + "brightness",150), false);
            SetInput(true);
            SetCursor(true);
        }

        void ReadControls()
        {
            for (int i=0; i<keys.Length; i++)
                keys[i]=(Key)PlayerPrefs.GetInt(Pref+"key"+i,(int)Defaults[i]);
            // Invalid or duplicate values can come from an older settings schema.
            for (int i=0;i<keys.Length;i++)
                if (!Allowed(keys[i]) || Array.IndexOf(keys,keys[i])!=i)
                { Array.Copy(Defaults,keys,keys.Length); break; }
            for (int i=0; i<keys.Length; i++) Apply(i);
            Sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"sensitivity",1),.2f,3);
            Invert=PlayerPrefs.GetInt(Pref+"invert",0)!=0;
        }

        static void SetCursor(bool locked)
        {
            Cursor.lockState=locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible=!locked;
        }

        void SetInput(bool active)
        {
            if (active) {move.Enable();jump.Enable();sprint.Enable();}
            else {move.Disable();jump.Disable();sprint.Disable();}
        }

        void Update()
        {
            if(Paused || Time.frameCount<=resumeFrame)return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) SetCursor(false);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) SetCursor(true);
            if (Cursor.lockState != CursorLockMode.Locked || Paused || Time.frameCount<=resumeFrame) return;
            var mouse=Mouse.current;
            if (mouse!=null && Cursor.lockState==CursorLockMode.Locked)
            {
                Vector2 look=mouse.delta.ReadValue()*(Sensitivity*.085f);
                transform.Rotate(0,look.x,0);
                pitch=Mathf.Clamp(pitch+(Invert?look.y:-look.y),-84,84);
                eyes.localRotation=Quaternion.Euler(pitch,0,0);
            }
            var axes=Vector2.ClampMagnitude(move.ReadValue<Vector2>(),1);
            var motion=transform.right*axes.x+transform.forward*axes.y;
            bool running=sprint.IsPressed() && axes.sqrMagnitude>.01f;
            float speed=running?walkSpeed*1.55f:walkSpeed;
            horizontalVelocity=Vector3.MoveTowards(horizontalVelocity,motion*speed,(axes.sqrMagnitude>.01f?24f:34f)*Time.deltaTime);
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,restingFov+(running?3f:0f),1-Mathf.Exp(-7f*Time.deltaTime));
            if (motor.isGrounded)
            {
                vertical=-2;
                if (jump.WasPressedThisFrame()) vertical=4.9f;
            }
            vertical=Mathf.Max(vertical-16*Time.deltaTime,-24);
            var beforeMove = transform.position;
            motor.Move((horizontalVelocity+Vector3.up*vertical)*Time.deltaTime);
            var displacement = transform.position - beforeMove;
            displacement.y = 0;
            if (!motor.isGrounded || axes.sqrMagnitude < .01f) { strideDistance = 0; return; }
            strideDistance += displacement.magnitude;
            float stride = running ? 1.62f : 1.45f;
            if (strideDistance < stride || !footsteps || bootSteps == null || bootSteps.Length == 0) return;
            strideDistance %= stride;
            footsteps.pitch = running ? 1.06f : .96f;
            footsteps.PlayOneShot(bootSteps[nextBoot], running ? .8f : .52f);
            nextBoot = (nextBoot + 1) % bootSteps.Length;
        }

        public void Pause(bool on)
        {
            if(on==Paused)return;
            Paused=on;
            if(on){priorTime=Time.timeScale;Time.timeScale=0;}
            else {Time.timeScale=priorTime;resumeFrame=Time.frameCount+1;}
            SetInput(!on);SetCursor(!on);
        }

        public void SetBrightness(int percent,bool persist=true)
        {
            Brightness=Mathf.Clamp(Mathf.RoundToInt(percent/5f)*5,50,250);
            exposure.postExposure.Override(Mathf.Log(Brightness/100f,2));
            if(persist){PlayerPrefs.SetInt(Pref+"brightness",Brightness);PlayerPrefs.Save();}
        }

        public void MousePreferences(float sensitivity,bool invert)
        {
            Sensitivity=Mathf.Clamp(sensitivity,.2f,3f);Invert=invert;
            PlayerPrefs.SetFloat(Pref+"sensitivity",Sensitivity);PlayerPrefs.SetInt(Pref+"invert",Invert?1:0);PlayerPrefs.Save();
        }

        public static bool Allowed(Key k) => (k>=Key.A && k<=Key.Z) || (k>=Key.Digit1 && k<=Key.Digit0) ||
            k==Key.Space || k==Key.Tab || k==Key.LeftShift || k==Key.RightShift || k==Key.LeftCtrl || k==Key.RightCtrl ||
            k==Key.LeftArrow || k==Key.RightArrow || k==Key.UpArrow || k==Key.DownArrow;
        public int Owner(Key k)=>Array.IndexOf(keys,k);
        public string KeyName(int i)=>Keyboard.current?[keys[i]].displayName ?? keys[i].ToString();
        void Apply(int i)
        {
            var key=keys[i];
            string name=Keyboard.current?[key].name ?? key.ToString();
            var action=i<4?move:(i==4?jump:sprint);
            int index=i<4?action.bindings.IndexOf(b=>b.isPartOfComposite && string.Equals(b.name,Parts[i],StringComparison.OrdinalIgnoreCase)):0;
            action.ApplyBindingOverride(index,"<Keyboard>/"+name);
        }

        public void Bind(int i,Key key,bool swap=true)
        {
            if (!Allowed(key))return;
            int other=Owner(key);
            if(other>=0 && other!=i)
            {
                Key replacement=keys[i];
                if(!swap)
                {
                    foreach(var candidate in Defaults)
                        if(candidate!=key && Owner(candidate)<0){replacement=candidate;break;}
                }
                keys[other]=replacement;Apply(other);PlayerPrefs.SetInt(Pref+"key"+other,(int)replacement);
            }
            keys[i]=key;Apply(i);PlayerPrefs.SetInt(Pref+"key"+i,(int)key);PlayerPrefs.Save();
        }

        public void ResetControls()
        {
            Array.Copy(Defaults,keys,keys.Length);
            for(int i=0;i<keys.Length;i++){Apply(i);PlayerPrefs.DeleteKey(Pref+"key"+i);}
            MousePreferences(1,false);
        }

        void OnDestroy()
        {
            if(Paused)Time.timeScale=priorTime;
            move.Dispose();jump.Dispose();sprint.Dispose();
            if(runtimeProfile){foreach(var component in runtimeProfile.components)Destroy(component);Destroy(runtimeProfile);}
            SetCursor(false);
        }
    }
}

