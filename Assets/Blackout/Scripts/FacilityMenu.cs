using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Blackout
{
    [DefaultExecutionOrder(-40)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class FacilityMenu : MonoBehaviour
    {
        public FacilityWalker walker;
        VisualElement root, panel, home, settings, display, controls, conflict;
        Button displayTab,controlsTab;
        Label heading, message,brightnessValue,mouseValue;
        SliderInt brightness;
        Slider mouse;
        Toggle invert;
        readonly Button[] bindings=new Button[6];
        int capture=-1,other=-1,openedFrame;
        Key candidate;

        void Start()
        {
            root=GetComponent<UIDocument>().rootVisualElement;
            panel=root.Q("overlay");home=root.Q("home");settings=root.Q("settings");
            display=root.Q("display");controls=root.Q("controls");conflict=root.Q("conflict");
            heading=root.Q<Label>("heading");message=root.Q<Label>("message");
            Hook("resume",()=>Open(false));Hook("settingsButton",()=>Settings(true));Hook("back",()=>Settings(false));
            displayTab=Hook("displayTab",()=>Tab(false));controlsTab=Hook("controlsTab",()=>Tab(true));
            brightness=root.Q<SliderInt>("brightness");brightnessValue=root.Q<Label>("brightnessValue");
            brightness.RegisterValueChangedCallback(e=>{walker.SetBrightness(e.newValue*5);Sync();});
            Hook("displayReset",()=>{walker.SetBrightness(150);Sync();});
            mouse=root.Q<Slider>("sensitivity");mouseValue=root.Q<Label>("mouseValue");invert=root.Q<Toggle>("invert");
            mouse.RegisterValueChangedCallback(e=>{walker.MousePreferences(e.newValue,walker.Invert);Sync();});
            invert.RegisterValueChangedCallback(e=>walker.MousePreferences(walker.Sensitivity,e.newValue));
            for(int i=0;i<bindings.Length;i++)
            {
                int index=i;
                var row=new VisualElement();row.AddToClassList("row");
                row.Add(new Label(FacilityWalker.Labels[i]));
                bindings[i]=new Button(()=>BeginCapture(index));bindings[i].AddToClassList("key");row.Add(bindings[i]);
                root.Q("bindings").Add(row);
            }
            Hook("controlsReset",()=>{Cancel();walker.ResetControls();Sync();});
            Hook("swap",()=>Resolve(true));Hook("replace",()=>Resolve(false));Hook("cancel",Cancel);
            root.RegisterCallback<NavigationSubmitEvent>(e=>{if(capture>=0)e.StopImmediatePropagation();},TrickleDown.TrickleDown);
            Show(panel,false);
        }

        Button Hook(string name,System.Action f){var b=root.Q<Button>(name);b.clicked+=f;return b;}
        static void Show(VisualElement e,bool on)=>e.style.display=on?DisplayStyle.Flex:DisplayStyle.None;
        static bool Visible(VisualElement e)=>e.style.display.value!=DisplayStyle.None;
        void Open(bool on)
        {
            walker.Pause(on);Show(panel,on);
            if(on){Settings(false);root.Q<Button>("resume").Focus();}
            else Cancel();
        }
        void Settings(bool on)
        {
            Cancel();Show(home,!on);Show(settings,on);heading.text=on?"Settings":"Paused";
            if(on){Tab(false);displayTab.Focus();}
            else root.Q<Button>("resume").Focus();
        }
        void Tab(bool keys)
        {
            Cancel();Show(display,!keys);Show(controls,keys);
            displayTab.EnableInClassList("selected",!keys);controlsTab.EnableInClassList("selected",keys);Sync();
        }
        void Sync()
        {
            brightness.SetValueWithoutNotify(walker.Brightness/5);brightnessValue.text=walker.Brightness+"%";
            mouse.SetValueWithoutNotify(walker.Sensitivity);mouseValue.text=walker.Sensitivity.ToString("0.0")+"×";
            invert.SetValueWithoutNotify(walker.Invert);
            for(int i=0;i<bindings.Length;i++)bindings[i].text=walker.KeyName(i);
        }
        void BeginCapture(int i)
        {
            Cancel();capture=i;openedFrame=Time.frameCount;bindings[i].text="Press a key";
            message.text="Press a movement key. Esc cancels.";
        }
        void Cancel()
        {
            capture=other=-1;Show(conflict,false);message.text="";if(bindings[0]!=null)Sync();
        }
        void Resolve(bool swap){walker.Bind(capture,candidate,swap);Cancel();}
        void Update()
        {
            var kb=Keyboard.current;if(root==null || kb==null)return;
            if(kb.escapeKey.wasPressedThisFrame)
            {
                if(capture>=0)Cancel();
                else if(walker.Paused && Visible(settings))Settings(false);
                else Open(!walker.Paused);
                return;
            }
            if(capture<0 || other>=0 || Time.frameCount<=openedFrame)return;
            foreach(var key in kb.allKeys)
            {
                if(!key.wasPressedThisFrame)continue;
                if(!FacilityWalker.Allowed(key.keyCode)){message.text="Choose a letter, number, arrow or movement modifier.";return;}
                candidate=key.keyCode;other=walker.Owner(candidate);
                if(other>=0 && other!=capture)
                {
                    message.text=key.displayName+" is assigned to "+FacilityWalker.Labels[other]+".";
                    Show(conflict,true);
                }
                else Resolve(true);
                return;
            }
        }
    }
}
