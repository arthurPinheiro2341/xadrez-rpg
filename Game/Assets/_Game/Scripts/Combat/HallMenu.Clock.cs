using UnityEngine;

namespace XadrezRpg.Combat
{
    public readonly struct TimeControl
    {
        public const int MaxMinutes = 60, MaxBonus = 60;
        public static TimeControl Standard => new(7, 3);
        public readonly int Minutes, Bonus;
        public readonly bool Unlimited;
        private TimeControl(int minutes, int bonus, bool unlimited = false)
        {
            Minutes = minutes;
            Bonus = bonus;
            Unlimited = unlimited;
        }

        public TimeControl WithUnlimited(bool enabled) => new(Minutes, Bonus, enabled);
        public static bool TryCreate(int minutes, int bonus, out TimeControl control)
        {
            bool valid = minutes >= 1 && minutes <= MaxMinutes && bonus >= 0 && bonus <= MaxBonus;
            control = valid ? new TimeControl(minutes, bonus) : Standard;
            return valid;
        }

        public override string ToString() => Unlimited ? "Sem limite" : $"{Minutes} min + {Bonus} s por jogada";
    }

    public sealed partial class HallMenu
    {
        private const string MinutesKey = "hall.clock.minutes", BonusKey = "hall.clock.increment";
        private const string UnlimitedKey = "hall.clock.unlimited";
        private TimeControl selectedClock, draftClock, matchClock;
        private static TimeControl? nextClock;
        private Page clockReturn;

        private void ReadTimeControl()
        {
            var defaults = Resources.Load<RpgBalance>("RpgBalance");
            int minutes = PlayerPrefs.GetInt(MinutesKey, defaults ? defaults.initialSeconds / 60 : TimeControl.Standard.Minutes);
            int bonus = PlayerPrefs.GetInt(BonusKey, defaults ? defaults.incrementSeconds : TimeControl.Standard.Bonus);
            TimeControl.TryCreate(minutes, bonus, out selectedClock);
            selectedClock = selectedClock.WithUnlimited(PlayerPrefs.GetInt(UnlimitedKey, 0) == 1);
            if (nextMode >= 0 && nextClock.HasValue) selectedClock = nextClock.Value;
            nextClock = null;
        }

        private void OpenTimeControl()
        {
            if (page != Page.Home && page != Page.NewGame) return;
            clockReturn = page;
            draftClock = selectedClock;
            SetPage(Page.ClockSetup);
        }

        private void SetTimeControl(int minutes, int bonus)
        {
            if (page != Page.ClockSetup || draftClock.Unlimited || !TimeControl.TryCreate(minutes,bonus,out var valid)) return;
            draftClock = valid;
        }

        private void SetUnlimited(bool enabled)
        {
            if (page == Page.ClockSetup) draftClock = draftClock.WithUnlimited(enabled);
        }

        private void SaveTimeControl()
        {
            if (page != Page.ClockSetup || !TimeControl.TryCreate(draftClock.Minutes,draftClock.Bonus,out var valid)) return;
            selectedClock = valid.WithUnlimited(draftClock.Unlimited);
            PlayerPrefs.SetInt(UnlimitedKey, selectedClock.Unlimited ? 1 : 0);
            PlayerPrefs.SetInt(MinutesKey, valid.Minutes);
            PlayerPrefs.SetInt(BonusKey, valid.Bonus);
            PlayerPrefs.Save();
            SetPage(clockReturn);
        }

        private void DrawTimeControl(float x, float y, float w)
        {
            void Step(float top, string title, string unit, int value, int min, int max, bool minutes)
            {
                Text(new Rect(x,y+top,w,25), title, 17, Trim);
                void Change(int delta) => SetTimeControl(draftClock.Minutes + (minutes ? delta : 0),
                    draftClock.Bonus + (minutes ? 0 : delta));
                GUI.enabled = value > min;
                if (DrawButton(new Rect(x+40,y+top+29,106,48), "−1 " + unit)) Change(-1);
                GUI.enabled = value < max;
                if (DrawButton(new Rect(x+w-146,y+top+29,106,48), "+1 " + unit)) Change(1);
                GUI.enabled = true;
                Text(new Rect(x,y+top+30,w,44), value.ToString(), 26, Cream);
            }
            var timed = new Rect(x+40,y+102,170,47);
            var unlimited = new Rect(x+w-210,y+102,170,47);
            if (DrawButton(timed,"Com tempo",!draftClock.Unlimited)) SetUnlimited(false);
            if (DrawButton(unlimited,"Sem limite",draftClock.Unlimited)) SetUnlimited(true);
            var chosen = draftClock.Unlimited ? unlimited : timed;
            Gem(chosen.center.x,chosen.yMax+2,4,Glow);
            if (draftClock.Unlimited)
            {
                Text(new Rect(x+40,y+193,w-80,44), "Jogue no seu ritmo", 23, Glow);
                Text(new Rect(x+48,y+239,w-96,72), "Os dois lados têm tempo livre para pensar. Ninguém perde por tempo.", 18, Cream, false);
            }
            else
            {
                Step(165,"Minutos por lado","min",draftClock.Minutes,1,TimeControl.MaxMinutes,true);
                Step(245,"Incremento por turno","s",draftClock.Bonus,0,TimeControl.MaxBonus,false);
            }
            Text(new Rect(x,y+332,w,36), draftClock.ToString(), 21, Glow);
            if (DrawButton(new Rect(x+56,y+374,w-112,47),"Restaurar 7 min + 3 s")) draftClock = TimeControl.Standard;
            if (DrawButton(new Rect(x+40,y+433,170,49),"Cancelar")) SetPage(clockReturn);
            else if (DrawButton(new Rect(x+w-210,y+433,170,49),"Aplicar",true)) SaveTimeControl();
        }
    }
}
