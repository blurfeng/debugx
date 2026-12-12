namespace DebugxLog.Tests
{
    // A project-style DebugxManager subclass that records how often Create() ran.
    // 仿项目写法的 DebugxManager 子类，记录 Create() 被调用的次数。
    public class ProbeDebugxManager : DebugxManager
    {
        public static int CreateCalls;

        public override void Create() => CreateCalls++;
    }
}
