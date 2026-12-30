using System.Collections.Generic;
using RimWorld;
using Verse;

namespace AutoWorkScheduler
{
    /// <summary>What every colonist can do in every job, read once per pass, because each part of the pass needs it.</summary>
    public sealed class SkillSheet
    {
        private int _works;
        private bool[] _disabled = new bool[0];
        private float[] _average = new float[0];
        private Passion[] _passion = new Passion[0];

        public void Fill(List<Pawn> colonists, List<WorkTypeDef> works)
        {
            _works = works.Count;
            int size = colonists.Count * _works;
            if (_disabled.Length < size)
            {
                _disabled = new bool[size];
                _average = new float[size];
                _passion = new Passion[size];
            }
            for (int p = 0; p < colonists.Count; p++)
            {
                Pawn pawn = colonists[p];
                for (int w = 0; w < _works; w++)
                {
                    int i = p * _works + w;
                    WorkTypeDef work = works[w];
                    _disabled[i] = pawn.WorkTypeIsDisabled(work);
                    bool known = !_disabled[i] && pawn.skills != null;
                    _average[i] = known ? pawn.skills.AverageOfRelevantSkillsFor(work) : 0f;
                    _passion[i] = known ? pawn.skills.MaxPassionOfRelevantSkillsFor(work) : Passion.None;
                }
            }
        }

        public bool Disabled(int colonist, int work) => _disabled[colonist * _works + work];
        public float Average(int colonist, int work) => _average[colonist * _works + work];
        public Passion PassionFor(int colonist, int work) => _passion[colonist * _works + work];
    }
}
