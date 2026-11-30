using System;
using System.Collections.Generic;
using Spatium.Services.Flow;

namespace Spatium.Gameplay.Company.Flow
{
    /// <summary>The company scene's screens (UX year-one §1.1).</summary>
    public enum CompanyScreen
    {
        Board = 0,
        Design = 1,
        Watch = 2,
        Record = 3,

        /// <summary>Jobs and the Manifest (UX §3): over the dimmed Board.</summary>
        Jobs = 4,
    }

    /// <summary>Marker for the company machine's states, so nothing else can be enrolled in it (rules §4).</summary>
    public interface ICompanyFlowState : IState
    {
        CompanyScreen Screen { get; }
    }

    /// <summary>The company scene's machine of screens, as its consumers see it: <c>Board ⇄ Jobs ⇄ Design ⇄ Watch → Record</c>.</summary>
    public interface ICompanyFlowStateMachine : IStateMachine<ICompanyFlowState>
    {
    }

    /// <summary>Its build-time role: enrol the states and hand it to the manager. Held only by <see cref="BuildCompanyFlowCommand"/>.</summary>
    public interface ICompanyFlowStateMachineSetup : IStateRegistry<ICompanyFlowState>, ITickableStateMachine
    {
    }

    public sealed class CompanyFlowStateMachine : StateMachine<ICompanyFlowState>, ICompanyFlowStateMachine, ICompanyFlowStateMachineSetup
    {
    }

    /// <summary>The screen that is up, for the presenters (they show and hide on it; none decides it).</summary>
    public interface ICompanyScreenReader
    {
        CompanyScreen Screen { get; }

        /// <summary>False until the year is started or loaded and the machine has entered its first state.</summary>
        bool Ready { get; }
    }

    /// <summary>Written by the machine's states as they are entered.</summary>
    public interface ICompanyScreenControl
    {
        void Show(CompanyScreen screen);
    }

    public sealed class CompanyScreenBoard : ICompanyScreenReader, ICompanyScreenControl
    {
        public CompanyScreen Screen { get; private set; }
        public bool Ready { get; private set; }

        public void Show(CompanyScreen screen)
        {
            Screen = screen;
            Ready = true;
        }
    }

    /// <summary>The moves between the company's screens (keys <c>B</c>, <c>D</c>, <c>W</c>, <c>R</c>; a placeholder's way back).</summary>
    public interface ICompanyFlow
    {
        void Go(CompanyScreen screen);
    }

    /// <summary>The one table from a screen to its state (rules §7: a switch on a kind lives in one place).</summary>
    public sealed class CompanyFlow : ICompanyFlow
    {
        readonly Dictionary<CompanyScreen, Action> _moves;

        public CompanyFlow(ICompanyFlowStateMachine machine)
        {
            if (machine == null) throw new ArgumentNullException(nameof(machine));
            _moves = new Dictionary<CompanyScreen, Action>
            {
                { CompanyScreen.Board, () => machine.ChangeTo<BoardFlowState>() },
                { CompanyScreen.Design, () => machine.ChangeTo<DesignFlowState>() },
                { CompanyScreen.Watch, () => machine.ChangeTo<WatchFlowState>() },
                { CompanyScreen.Record, () => machine.ChangeTo<RecordFlowState>() },
                { CompanyScreen.Jobs, () => machine.ChangeTo<JobsFlowState>() },
            };
        }

        public void Go(CompanyScreen screen) => _moves[screen]();
    }

    /// <summary>A state that puts its screen up. Orchestration only.</summary>
    public abstract class CompanyScreenState : ICompanyFlowState
    {
        readonly ICompanyScreenControl _screens;

        protected CompanyScreenState(ICompanyScreenControl screens)
        {
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
        }

        public abstract CompanyScreen Screen { get; }

        public void OnEnter() => _screens.Show(Screen);

        public void OnExit()
        {
        }

        public void Tick(float deltaTime)
        {
        }
    }

    /// <summary>The Board is up: home (UX year-one §2).</summary>
    public sealed class BoardFlowState : CompanyScreenState
    {
        public BoardFlowState(ICompanyScreenControl screens) : base(screens)
        {
        }

        public override CompanyScreen Screen => CompanyScreen.Board;
    }

    /// <summary>Jobs and the Manifest are up, over the Board (UX year-one §3).</summary>
    public sealed class JobsFlowState : CompanyScreenState
    {
        public JobsFlowState(ICompanyScreenControl screens) : base(screens)
        {
        }

        public override CompanyScreen Screen => CompanyScreen.Jobs;
    }

    /// <summary>The design desk (UX year-one §4).</summary>
    public sealed class DesignFlowState : CompanyScreenState
    {
        public DesignFlowState(ICompanyScreenControl screens) : base(screens)
        {
        }

        public override CompanyScreen Screen => CompanyScreen.Design;
    }

    /// <summary>
    /// Where a company flight is watched (S8 T6): the launch scene, opened beside the company's own and taken away again. Implemented in
    /// the composition root (it loads a scene and parents its scope); the Watch state only asks.
    /// </summary>
    public interface IWatchStage
    {
        void Open();

        void Close();
    }

    /// <summary>A flight watched (UX year-one §5): the launch scene is up for as long as the state is.</summary>
    public sealed class WatchFlowState : ICompanyFlowState
    {
        readonly ICompanyScreenControl _screens;
        readonly IWatchStage _stage;

        public WatchFlowState(ICompanyScreenControl screens, IWatchStage stage)
        {
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
            _stage = stage ?? throw new ArgumentNullException(nameof(stage));
        }

        public CompanyScreen Screen => CompanyScreen.Watch;

        public void OnEnter()
        {
            _screens.Show(Screen);
            _stage.Open();
        }

        public void OnExit() => _stage.Close();

        public void Tick(float deltaTime)
        {
        }
    }

    /// <summary>The Record, and the year's end (UX year-one §6).</summary>
    public sealed class RecordFlowState : CompanyScreenState
    {
        public RecordFlowState(ICompanyScreenControl screens) : base(screens)
        {
        }

        public override CompanyScreen Screen => CompanyScreen.Record;
    }
}
