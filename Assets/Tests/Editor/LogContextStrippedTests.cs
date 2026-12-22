#undef DEBUG_X // This file compiles like a project without DEBUG_X; must stay the first line. 本文件按没有 DEBUG_X 的工程编译；必须保持在第一行。
using NUnit.Framework;

namespace DebugxLog.Tests
{
    // P2-4: without DEBUG_X the calls that take a context are removed by the compiler, arguments included.
    // P2-4：没有 DEBUG_X 时，带 context 的调用连同参数都会被编译器移除。
    public class LogContextStrippedTests
    {
        private int _evaluated;

        private string Message()
        {
            _evaluated++;
            return "this must never be evaluated";
        }

        [Test]
        public void WithoutDebugX_CallsAreRemoved()
        {
            Debugx.Log(1, Message(), null);
            Debugx.LogWarning(1, Message(), null);
            Debugx.LogError(1, Message(), null);
            Debugx.Log("Blur", Message(), null);
            Debugx.LogWarning("Blur", Message(), null);
            Debugx.LogError("Blur", Message(), null);
            DebugxLogger.LogNormal(Message(), null);
            DebugxLogger.LogWarningNormal(Message(), null);
            DebugxLogger.LogErrorNormal(Message(), null);

            Assert.AreEqual(0, _evaluated);
        }
    }
}
