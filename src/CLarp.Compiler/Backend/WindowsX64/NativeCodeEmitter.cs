using System.Numerics;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Semantics;

namespace CLarp.Compiler.Backend.WindowsX64;

internal sealed class NativeCodeEmitter
{
    private const string EntryPointLabel = "entrypoint";
    private const string RuntimeWrite = "runtime.write";
    private const string RuntimeWriteLine = "runtime.write_line";
    private const string RuntimeWriteError = "runtime.write_error";
    private const string RuntimeWriteBool = "runtime.write_bool";
    private const string RuntimeWriteI32 = "runtime.write_i32";
    private const string RuntimeReadLine = "runtime.read_line";
    private const string RuntimeReadI32 = "runtime.read_i32";
    private const string RuntimeReadBool = "runtime.read_bool";
    private const string RuntimeAppendUtf8 = "runtime.append_utf8";
    private const string RuntimeStringEqual = "runtime.string_equal";

    private readonly IrProgram _program;
    private readonly X64CodeBuffer _code = new();
    private readonly NativeDataBuilder _data = new();
    private readonly NativeDataBuilder _writableData = new();
    private readonly List<NativeFunctionRange> _functions = [];
    private readonly Dictionary<string, string> _functionLabels =
        new(StringComparer.Ordinal);

    public NativeCodeEmitter(IrProgram program)
    {
        _program = program;
        for (int index = 0;
             index < program.Functions.Count;
             index++)
        {
            IrFunction function = program.Functions[index];
            if (!_functionLabels.TryAdd(
                    function.Name,
                    $"user.{index}.function"))
            {
                throw new NativeImageException(
                    "B5001",
                    $"função nativa duplicada `@{function.Name}`.");
            }
        }
    }

    public NativeCodeEmission Emit()
    {
        _data.AddRaw("runtime.newline", 0x0A);
        _data.AddRaw(
            "runtime.true",
            (byte)'t',
            (byte)'r',
            (byte)'u',
            (byte)'e');
        _data.AddRaw(
            "runtime.false",
            (byte)'f',
            (byte)'a',
            (byte)'l',
            (byte)'s',
            (byte)'e');
        _data.AddString("");
        _writableData.AddRaw(
            "runtime.console_skip_lf",
            0x00);

        EmitEntryPoint();
        for (int index = 0;
             index < _program.Functions.Count;
             index++)
        {
            EmitFunction(_program.Functions[index], index);
        }

        EmitRuntimeWrite();
        EmitRuntimeTextWrapper(
            RuntimeWriteLine,
            standardHandle: -11);
        EmitRuntimeTextWrapper(
            RuntimeWriteError,
            standardHandle: -12);
        EmitRuntimeWriteBool();
        EmitRuntimeWriteI32();
        EmitRuntimeAppendUtf8();
        EmitRuntimeReadLine();
        EmitRuntimeReadI32();
        EmitRuntimeReadBool();
        EmitRuntimeStringEqual();

        return new NativeCodeEmission(
            _code,
            _data,
            _writableData,
            _functions.ToArray(),
            EntryPointLabel);
    }

    private void EmitEntryPoint()
    {
        int begin = BeginFunction(EntryPointLabel, frameSize: 32);
        if (!_functionLabels.TryGetValue(
                "main",
                out string? mainLabel))
        {
            throw new NativeImageException(
                "B5001",
                "a IR não contém a função de entrada `main`.");
        }

        _code.EmitCall(mainLabel);
        _code.WriteBytes(0x89, 0xC1);
        _code.EmitCallImport("ExitProcess");
        _code.WriteByte(0xCC);
        EndFunction(EntryPointLabel, begin, frameSize: 32);
    }

    private void EmitFunction(IrFunction function, int functionIndex)
    {
        var layout = new StackLayout(function);
        string functionLabel = _functionLabels[function.Name];
        int begin = BeginFunction(
            functionLabel,
            layout.FrameSize);
        EmitParameterStores(function, layout);

        foreach (IrBasicBlock block in function.Blocks)
        {
            _code.MarkLabel(
                BlockLabel(functionIndex, block.Label.Name));
            foreach (IrInstruction instruction in block.Instructions)
            {
                EmitInstruction(instruction, layout);
            }

            EmitTerminator(
                block.Terminator,
                layout,
                functionIndex);
        }

        EndFunction(
            functionLabel,
            begin,
            layout.FrameSize);
    }

    private void EmitParameterStores(
        IrFunction function,
        StackLayout layout)
    {
        for (int index = 0;
             index < function.Parameters.Count;
             index++)
        {
            int destination = layout.VariableOffset(
                function.Parameters[index]);
            switch (index)
            {
                case 0:
                    EmitStoreRcx(destination);
                    break;
                case 1:
                    EmitStoreRdx(destination);
                    break;
                case 2:
                    EmitStoreR8(destination);
                    break;
                case 3:
                    EmitStoreR9(destination);
                    break;
                default:
                    EmitLoadRaxFromRbp(
                        checked(48 + (index - 4) * 8));
                    EmitStoreRax(destination);
                    break;
            }
        }
    }

    private void EmitInstruction(
        IrInstruction instruction,
        StackLayout layout)
    {
        switch (instruction)
        {
            case IrConstantInstruction constant:
                EmitConstant(constant, layout);
                break;

            case IrLoadInstruction load:
                EmitLoadRax(layout.VariableOffset(load.Variable));
                EmitStoreRax(layout.TemporaryOffset(load.Target));
                break;

            case IrStoreInstruction store:
                EmitLoadRax(layout.TemporaryOffset(store.Source));
                EmitStoreRax(layout.VariableOffset(store.Variable));
                break;

            case IrUnaryInstruction unary:
                EmitUnary(unary, layout);
                break;

            case IrBinaryInstruction binary:
                EmitBinary(binary, layout);
                break;

            case IrCallInstruction call:
                EmitCall(call, layout);
                break;

            default:
                throw new NativeImageException(
                    "B5003",
                    $"instrução `{instruction.GetType().Name}` "
                    + "não é suportada pelo backend x64.");
        }
    }

    private void EmitConstant(
        IrConstantInstruction constant,
        StackLayout layout)
    {
        if (constant.Value is BigInteger integer)
        {
            long value = constant.Target.Type == TypeSymbol.I32
                ? (int)integer
                : (uint)integer;
            EmitMovRaxImmediate(value);
        }
        else if (constant.Value is bool boolean)
        {
            EmitMovRaxImmediate(boolean ? 1 : 0);
        }
        else if (constant.Value is string text)
        {
            string label = _data.AddString(text);
            _code.EmitLeaRaxData(label);
        }
        else
        {
            throw new NativeImageException(
                "B5003",
                $"constante `{constant.Value.GetType().Name}` "
                + "não é suportada.");
        }

        EmitStoreRax(layout.TemporaryOffset(constant.Target));
    }

    private void EmitUnary(
        IrUnaryInstruction unary,
        StackLayout layout)
    {
        EmitLoadRax(layout.TemporaryOffset(unary.Operand));
        switch (unary.Operator)
        {
            case IrUnaryOperator.Identity:
                NormalizeRax(unary.Target.Type);
                break;
            case IrUnaryOperator.Negate:
                _code.WriteBytes(0xF7, 0xD8);
                NormalizeRax(TypeSymbol.I32);
                break;
            case IrUnaryOperator.LogicalNot:
                _code.WriteBytes(0x85, 0xC0);
                _code.WriteBytes(0x0F, 0x94, 0xC0);
                _code.WriteBytes(0x0F, 0xB6, 0xC0);
                break;
            default:
                throw new NativeImageException(
                    "B5003",
                    $"operação unária `{unary.Operator}` não suportada.");
        }

        EmitStoreRax(layout.TemporaryOffset(unary.Target));
    }

    private void EmitBinary(
        IrBinaryInstruction binary,
        StackLayout layout)
    {
        if (binary.Left.Type == TypeSymbol.Str)
        {
            EmitStringComparison(binary, layout);
            return;
        }

        EmitLoadRax(layout.TemporaryOffset(binary.Left));
        EmitLoadRcx(layout.TemporaryOffset(binary.Right));
        bool arithmetic = true;

        switch (binary.Operator)
        {
            case IrBinaryOperator.Add:
                _code.WriteBytes(0x01, 0xC8);
                break;
            case IrBinaryOperator.Subtract:
                _code.WriteBytes(0x29, 0xC8);
                break;
            case IrBinaryOperator.Multiply:
                _code.WriteBytes(0x0F, 0xAF, 0xC1);
                break;
            case IrBinaryOperator.Divide:
                EmitDivision(
                    binary.Left.Type,
                    remainder: false);
                break;
            case IrBinaryOperator.Remainder:
                EmitDivision(
                    binary.Left.Type,
                    remainder: true);
                break;
            case IrBinaryOperator.Equal:
                arithmetic = false;
                EmitComparison(0x94);
                break;
            case IrBinaryOperator.NotEqual:
                arithmetic = false;
                EmitComparison(0x95);
                break;
            case IrBinaryOperator.Less:
                arithmetic = false;
                EmitComparison(
                    binary.Left.Type == TypeSymbol.I32
                        ? (byte)0x9C
                        : (byte)0x92);
                break;
            case IrBinaryOperator.LessOrEqual:
                arithmetic = false;
                EmitComparison(
                    binary.Left.Type == TypeSymbol.I32
                        ? (byte)0x9E
                        : (byte)0x96);
                break;
            case IrBinaryOperator.Greater:
                arithmetic = false;
                EmitComparison(
                    binary.Left.Type == TypeSymbol.I32
                        ? (byte)0x9F
                        : (byte)0x97);
                break;
            case IrBinaryOperator.GreaterOrEqual:
                arithmetic = false;
                EmitComparison(
                    binary.Left.Type == TypeSymbol.I32
                        ? (byte)0x9D
                        : (byte)0x93);
                break;
            default:
                throw new NativeImageException(
                    "B5003",
                    $"operação binária `{binary.Operator}` "
                    + "não suportada.");
        }

        if (arithmetic)
        {
            NormalizeRax(binary.Target.Type);
        }

        EmitStoreRax(layout.TemporaryOffset(binary.Target));
    }

    private void EmitStringComparison(
        IrBinaryInstruction binary,
        StackLayout layout)
    {
        if (binary.Operator
            is not (IrBinaryOperator.Equal
                or IrBinaryOperator.NotEqual))
        {
            throw new NativeImageException(
                "B5003",
                $"operação `{binary.Operator}` não é válida para `str`.");
        }

        EmitLoadRcx(layout.TemporaryOffset(binary.Left));
        EmitLoadRdx(layout.TemporaryOffset(binary.Right));
        _code.EmitCall(RuntimeStringEqual);
        if (binary.Operator == IrBinaryOperator.NotEqual)
        {
            _code.WriteBytes(0x83, 0xF0, 0x01);
        }

        EmitStoreRax(layout.TemporaryOffset(binary.Target));
    }

    private void EmitDivision(TypeSymbol type, bool remainder)
    {
        if (type == TypeSymbol.I32)
        {
            _code.WriteByte(0x99);
            _code.WriteBytes(0xF7, 0xF9);
            if (remainder)
            {
                _code.WriteBytes(0x89, 0xD0);
            }

            return;
        }

        _code.WriteBytes(0x31, 0xD2);
        _code.WriteBytes(0xF7, 0xF1);
        if (remainder)
        {
            _code.WriteBytes(0x89, 0xD0);
        }
    }

    private void EmitComparison(byte setConditionOpcode)
    {
        _code.WriteBytes(0x39, 0xC8);
        _code.WriteBytes(0x0F, setConditionOpcode, 0xC0);
        _code.WriteBytes(0x0F, 0xB6, 0xC0);
    }

    private void EmitCall(
        IrCallInstruction call,
        StackLayout layout)
    {
        for (int index = 0;
             index < call.Arguments.Count;
             index++)
        {
            int source = layout.TemporaryOffset(
                call.Arguments[index]);
            switch (index)
            {
                case 0:
                    EmitLoadRcx(source);
                    break;
                case 1:
                    EmitLoadRdx(source);
                    break;
                case 2:
                    EmitLoadR8(source);
                    break;
                case 3:
                    EmitLoadR9(source);
                    break;
                default:
                    EmitLoadRax(source);
                    EmitStoreRaxToRsp(
                        checked(32 + (index - 4) * 8));
                    break;
            }
        }

        _code.EmitCall(GetCallTarget(call.Function));
        if (call.Target is not null)
        {
            NormalizeRax(call.Target.Type);
            EmitStoreRax(layout.TemporaryOffset(call.Target));
        }
    }

    private string GetCallTarget(IrFunctionReference function)
    {
        if (!function.IsExternal)
        {
            if (_functionLabels.TryGetValue(
                    function.Name,
                    out string? label))
            {
                return label;
            }

            throw new NativeImageException(
                "B5001",
                $"função interna inexistente `@{function.Name}`.");
        }

        return function.Name switch
        {
            "std.io::write_line" => RuntimeWriteLine,
            "std.io::write_i32" => RuntimeWriteI32,
            "std.io::write_bool" => RuntimeWriteBool,
            "std.io::write_error" => RuntimeWriteError,
            "std.io::read_line" => RuntimeReadLine,
            "std.io::read_i32" => RuntimeReadI32,
            "std.io::read_bool" => RuntimeReadBool,
            _ => throw new NativeImageException(
                "B5003",
                $"função externa `@{function.Name}` não suportada."),
        };
    }

    private void EmitTerminator(
        IrTerminator terminator,
        StackLayout layout,
        int functionIndex)
    {
        switch (terminator)
        {
            case IrJumpTerminator jump:
                _code.EmitJump(
                    BlockLabel(functionIndex, jump.Target.Name));
                break;

            case IrBranchTerminator branch:
                EmitLoadRax(
                    layout.TemporaryOffset(branch.Condition));
                _code.WriteBytes(0x85, 0xC0);
                _code.EmitConditionalJump(
                    0x85,
                    BlockLabel(
                        functionIndex,
                        branch.TrueTarget.Name));
                _code.EmitJump(
                    BlockLabel(
                        functionIndex,
                        branch.FalseTarget.Name));
                break;

            case IrReturnTerminator result:
                if (result.Value is null)
                {
                    _code.WriteBytes(0x31, 0xC0);
                }
                else
                {
                    EmitLoadRax(
                        layout.TemporaryOffset(result.Value));
                    NormalizeRax(result.Value.Type);
                }

                EmitEpilogue();
                break;

            default:
                throw new NativeImageException(
                    "B5003",
                    $"terminador `{terminator.GetType().Name}` "
                    + "não suportado.");
        }
    }

    private void EmitRuntimeWrite()
    {
        const int frameSize = 80;
        int begin = BeginFunction(RuntimeWrite, frameSize);
        EmitStoreRcx(-8);
        EmitStoreRdx(-16);
        EmitStoreR8(-24);
        _code.WriteBytes(0x44, 0x89, 0xC1);
        _code.EmitCallImport("GetStdHandle");
        _code.WriteBytes(0x48, 0x89, 0xC1);
        EmitLoadRdx(-8);
        EmitLoadR8(-16);
        _code.WriteBytes(0x4C, 0x8D, 0x4D, 0xE0);
        _code.WriteBytes(
            0x48,
            0xC7,
            0x44,
            0x24,
            0x20,
            0x00,
            0x00,
            0x00,
            0x00);
        _code.EmitCallImport("WriteFile");
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(RuntimeWrite, begin, frameSize);
    }

    private void EmitRuntimeTextWrapper(
        string label,
        int standardHandle)
    {
        const int frameSize = 32;
        int begin = BeginFunction(label, frameSize);
        _code.WriteBytes(0x48, 0x8B, 0x51, 0xF8);
        EmitMovR8DImmediate(standardHandle);
        _code.EmitCall(RuntimeWrite);
        _code.EmitLeaRcxData("runtime.newline");
        _code.WriteBytes(0xBA, 0x01, 0x00, 0x00, 0x00);
        EmitMovR8DImmediate(standardHandle);
        _code.EmitCall(RuntimeWrite);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(label, begin, frameSize);
    }

    private void EmitRuntimeWriteBool()
    {
        const int frameSize = 32;
        int begin = BeginFunction(RuntimeWriteBool, frameSize);
        string falseLabel = "runtime.write_bool.false";
        string selectedLabel = "runtime.write_bool.selected";
        _code.WriteBytes(0x85, 0xC9);
        _code.EmitConditionalJump(0x84, falseLabel);
        _code.EmitLeaRcxData("runtime.true");
        _code.WriteBytes(0xBA, 0x04, 0x00, 0x00, 0x00);
        _code.EmitJump(selectedLabel);
        _code.MarkLabel(falseLabel);
        _code.EmitLeaRcxData("runtime.false");
        _code.WriteBytes(0xBA, 0x05, 0x00, 0x00, 0x00);
        _code.MarkLabel(selectedLabel);
        EmitMovR8DImmediate(-11);
        _code.EmitCall(RuntimeWrite);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(RuntimeWriteBool, begin, frameSize);
    }

    private void EmitRuntimeWriteI32()
    {
        const int frameSize = 96;
        int begin = BeginFunction(RuntimeWriteI32, frameSize);
        string positiveLabel = "runtime.write_i32.positive";
        string loopLabel = "runtime.write_i32.loop";
        string writeLabel = "runtime.write_i32.write";

        _code.WriteBytes(0x48, 0x63, 0xC1);
        _code.WriteBytes(0x45, 0x31, 0xC0);
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x8D, positiveLabel);
        _code.WriteBytes(0x48, 0xF7, 0xD8);
        _code.WriteBytes(
            0x41,
            0xB8,
            0x01,
            0x00,
            0x00,
            0x00);

        _code.MarkLabel(positiveLabel);
        _code.WriteBytes(0x4C, 0x8D, 0x55, 0xE0);
        _code.WriteBytes(0x45, 0x31, 0xC9);
        _code.MarkLabel(loopLabel);
        _code.WriteBytes(0x31, 0xD2);
        _code.WriteBytes(
            0x41,
            0xBB,
            0x0A,
            0x00,
            0x00,
            0x00);
        _code.WriteBytes(0x49, 0xF7, 0xF3);
        _code.WriteBytes(0x80, 0xC2, 0x30);
        _code.WriteBytes(0x49, 0xFF, 0xCA);
        _code.WriteBytes(0x41, 0x88, 0x12);
        _code.WriteBytes(0x49, 0xFF, 0xC1);
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x85, loopLabel);
        _code.WriteBytes(0x45, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, writeLabel);
        _code.WriteBytes(0x49, 0xFF, 0xCA);
        _code.WriteBytes(0x41, 0xC6, 0x02, 0x2D);
        _code.WriteBytes(0x49, 0xFF, 0xC1);

        _code.MarkLabel(writeLabel);
        _code.WriteBytes(0x4C, 0x89, 0xD1);
        _code.WriteBytes(0x4C, 0x89, 0xCA);
        EmitMovR8DImmediate(-11);
        _code.EmitCall(RuntimeWrite);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(RuntimeWriteI32, begin, frameSize);
    }

    private void EmitRuntimeReadLine()
    {
        const int frameSize = 96;
        const int allocationSize = 8 + 4096;
        int begin = BeginFunction(RuntimeReadLine, frameSize);
        string allocationFailedLabel =
            "runtime.read_line.allocation_failed";
        string loopLabel = "runtime.read_line.loop";
        string consoleLoopLabel = "runtime.read_line.console_loop";
        string consoleProcessWordLabel =
            "runtime.read_line.console_process_word";
        string consoleLineFeedLabel =
            "runtime.read_line.console_line_feed";
        string consoleCarriageReturnLabel =
            "runtime.read_line.console_carriage_return";
        string consoleHighSurrogateLabel =
            "runtime.read_line.console_high_surrogate";
        string consoleInvalidPairLabel =
            "runtime.read_line.console_invalid_pair";
        string consoleHighEndedLabel =
            "runtime.read_line.console_high_ended";
        string consoleHighCarriageReturnLabel =
            "runtime.read_line.console_high_carriage_return";
        string consoleInvalidScalarLabel =
            "runtime.read_line.console_invalid_scalar";
        string consoleScalarReadyLabel =
            "runtime.read_line.console_scalar_ready";
        string overflowLabel = "runtime.read_line.overflow";
        string finalizeLabel = "runtime.read_line.finalize";
        string setLengthLabel = "runtime.read_line.set_length";

        _code.EmitCallImport("GetProcessHeap");
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, allocationFailedLabel);
        _code.WriteBytes(0x48, 0x89, 0xC1);
        _code.WriteBytes(0x31, 0xD2);
        EmitMovR8DImmediate(allocationSize);
        _code.EmitCallImport("HeapAlloc");
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, allocationFailedLabel);
        EmitStoreRax(-8);
        _code.WriteBytes(0x48, 0x8D, 0x48, 0x08);
        EmitStoreRcx(-16);
        _code.WriteBytes(0x31, 0xD2);
        EmitStoreRdx(-32);
        EmitStoreRdx(-56);

        _code.WriteByte(0xB9);
        _code.WriteInt32(-10);
        _code.EmitCallImport("GetStdHandle");
        EmitStoreRax(-24);
        EmitLoadRcx(-24);
        _code.WriteBytes(0x48, 0x8D, 0x55, 0xD4);
        _code.EmitCallImport("GetConsoleMode");
        _code.WriteBytes(0x85, 0xC0);
        _code.EmitConditionalJump(0x85, consoleLoopLabel);

        _code.MarkLabel(loopLabel);
        EmitLoadRcx(-24);
        _code.WriteBytes(0x48, 0x8D, 0x55, 0xD0);
        EmitMovR8DImmediate(1);
        _code.WriteBytes(0x4C, 0x8D, 0x4D, 0xD8);
        _code.WriteBytes(
            0x48,
            0xC7,
            0x44,
            0x24,
            0x20,
            0x00,
            0x00,
            0x00,
            0x00);
        _code.EmitCallImport("ReadFile");
        _code.WriteBytes(0x85, 0xC0);
        _code.EmitConditionalJump(0x84, finalizeLabel);
        _code.WriteBytes(0x83, 0x7D, 0xD8, 0x00);
        _code.EmitConditionalJump(0x84, finalizeLabel);
        _code.WriteBytes(0x0F, 0xB6, 0x45, 0xD0);
        _code.WriteBytes(0x3C, 0x0A);
        _code.EmitConditionalJump(0x84, finalizeLabel);

        EmitLoadRcx(-32);
        _code.WriteBytes(0x48, 0x81, 0xF9);
        _code.WriteInt32(4096);
        _code.EmitConditionalJump(0x83, overflowLabel);
        EmitLoadRdx(-16);
        _code.WriteBytes(0x88, 0x04, 0x0A);
        _code.WriteBytes(0x48, 0xFF, 0xC1);
        EmitStoreRcx(-32);
        _code.EmitJump(loopLabel);

        _code.MarkLabel(overflowLabel);
        _code.WriteBytes(
            0x48,
            0xC7,
            0x45,
            0xC8,
            0x01,
            0x00,
            0x00,
            0x00);
        _code.EmitJump(loopLabel);

        _code.MarkLabel(consoleLoopLabel);
        EmitReadConsoleWordCall();
        _code.WriteBytes(0x85, 0xC0);
        _code.EmitConditionalJump(0x84, finalizeLabel);
        _code.WriteBytes(0x83, 0x7D, 0xD8, 0x00);
        _code.EmitConditionalJump(0x84, finalizeLabel);
        _code.WriteBytes(0x0F, 0xB7, 0x45, 0xD0);

        _code.MarkLabel(consoleProcessWordLabel);
        _code.WriteBytes(0x3D, 0x0A, 0x00, 0x00, 0x00);
        _code.EmitConditionalJump(0x84, consoleLineFeedLabel);
        _code.EmitLeaR10WritableData(
            "runtime.console_skip_lf");
        _code.WriteBytes(0x41, 0xC6, 0x02, 0x00);
        _code.WriteBytes(0x3D, 0x0D, 0x00, 0x00, 0x00);
        _code.EmitConditionalJump(
            0x84,
            consoleCarriageReturnLabel);
        _code.WriteByte(0x3D);
        _code.WriteInt32(0xD800);
        _code.EmitConditionalJump(0x82, consoleScalarReadyLabel);
        _code.WriteByte(0x3D);
        _code.WriteInt32(0xDBFF);
        _code.EmitConditionalJump(0x86, consoleHighSurrogateLabel);
        _code.WriteByte(0x3D);
        _code.WriteInt32(0xDFFF);
        _code.EmitConditionalJump(0x86, consoleInvalidScalarLabel);
        _code.EmitJump(consoleScalarReadyLabel);

        _code.MarkLabel(consoleHighSurrogateLabel);
        _code.WriteBytes(0x89, 0x45, 0xCC);
        EmitReadConsoleWordCall();
        _code.WriteBytes(0x85, 0xC0);
        _code.EmitConditionalJump(0x84, consoleHighEndedLabel);
        _code.WriteBytes(0x83, 0x7D, 0xD8, 0x00);
        _code.EmitConditionalJump(0x84, consoleHighEndedLabel);
        _code.WriteBytes(0x0F, 0xB7, 0x45, 0xD0);
        _code.WriteBytes(0x3D, 0x0A, 0x00, 0x00, 0x00);
        _code.EmitConditionalJump(0x84, consoleHighEndedLabel);
        _code.WriteBytes(0x3D, 0x0D, 0x00, 0x00, 0x00);
        _code.EmitConditionalJump(
            0x84,
            consoleHighCarriageReturnLabel);
        _code.WriteByte(0x3D);
        _code.WriteInt32(0xDC00);
        _code.EmitConditionalJump(0x82, consoleInvalidPairLabel);
        _code.WriteByte(0x3D);
        _code.WriteInt32(0xDFFF);
        _code.EmitConditionalJump(0x87, consoleInvalidPairLabel);
        _code.WriteBytes(0x8B, 0x4D, 0xCC);
        _code.WriteBytes(0x81, 0xE9);
        _code.WriteInt32(0xD800);
        _code.WriteBytes(0xC1, 0xE1, 0x0A);
        _code.WriteByte(0x2D);
        _code.WriteInt32(0xDC00);
        _code.WriteBytes(0x01, 0xC8);
        _code.WriteByte(0x05);
        _code.WriteInt32(0x10000);
        _code.EmitJump(consoleScalarReadyLabel);

        _code.MarkLabel(consoleInvalidPairLabel);
        _code.WriteBytes(0x89, 0x45, 0xCC);
        _code.WriteByte(0xB8);
        _code.WriteInt32(0xFFFD);
        EmitAppendUtf8Call();
        _code.WriteBytes(0x8B, 0x45, 0xCC);
        _code.EmitJump(consoleProcessWordLabel);

        _code.MarkLabel(consoleHighEndedLabel);
        _code.WriteByte(0xB8);
        _code.WriteInt32(0xFFFD);
        EmitAppendUtf8Call();
        _code.EmitJump(finalizeLabel);

        _code.MarkLabel(consoleHighCarriageReturnLabel);
        _code.WriteByte(0xB8);
        _code.WriteInt32(0xFFFD);
        EmitAppendUtf8Call();
        _code.EmitJump(consoleCarriageReturnLabel);

        _code.MarkLabel(consoleInvalidScalarLabel);
        _code.WriteByte(0xB8);
        _code.WriteInt32(0xFFFD);

        _code.MarkLabel(consoleScalarReadyLabel);
        EmitAppendUtf8Call();
        _code.EmitJump(consoleLoopLabel);

        _code.MarkLabel(consoleLineFeedLabel);
        _code.EmitLeaR10WritableData(
            "runtime.console_skip_lf");
        _code.WriteBytes(0x41, 0x80, 0x3A, 0x00);
        _code.EmitConditionalJump(0x84, finalizeLabel);
        _code.WriteBytes(0x41, 0xC6, 0x02, 0x00);
        _code.EmitJump(consoleLoopLabel);

        _code.MarkLabel(consoleCarriageReturnLabel);
        _code.EmitLeaR10WritableData(
            "runtime.console_skip_lf");
        _code.WriteBytes(0x41, 0xC6, 0x02, 0x01);
        _code.EmitJump(finalizeLabel);

        _code.MarkLabel(finalizeLabel);
        EmitLoadRcx(-32);
        _code.WriteBytes(0x48, 0x83, 0x7D, 0xC8, 0x00);
        _code.EmitConditionalJump(0x85, setLengthLabel);
        _code.WriteBytes(0x48, 0x85, 0xC9);
        _code.EmitConditionalJump(0x84, setLengthLabel);
        EmitLoadRdx(-16);
        _code.WriteBytes(0x80, 0x7C, 0x0A, 0xFF, 0x0D);
        _code.EmitConditionalJump(0x85, setLengthLabel);
        _code.WriteBytes(0x48, 0xFF, 0xC9);

        _code.MarkLabel(setLengthLabel);
        EmitLoadRax(-8);
        _code.WriteBytes(0x48, 0x89, 0x08);
        _code.WriteBytes(0x48, 0x83, 0xC0, 0x08);
        EmitEpilogue();

        _code.MarkLabel(allocationFailedLabel);
        _code.EmitLeaRaxData(_data.AddString(""));
        EmitEpilogue();
        EndFunction(RuntimeReadLine, begin, frameSize);
    }

    private void EmitRuntimeAppendUtf8()
    {
        const int frameSize = 16;
        int begin = BeginFunction(RuntimeAppendUtf8, frameSize);
        string twoByteLabel = "runtime.append_utf8.two";
        string threeByteLabel = "runtime.append_utf8.three";
        string fourByteLabel = "runtime.append_utf8.four";
        string overflowLabel = "runtime.append_utf8.overflow";

        _code.WriteBytes(0x44, 0x89, 0xC0);
        _code.WriteBytes(0x83, 0xF8, 0x7F);
        _code.EmitConditionalJump(0x87, twoByteLabel);
        _code.WriteBytes(0x48, 0x81, 0xFA);
        _code.WriteInt32(4096);
        _code.EmitConditionalJump(0x83, overflowLabel);
        _code.WriteBytes(0x88, 0x04, 0x11);
        _code.WriteBytes(0x48, 0xFF, 0xC2);
        _code.WriteBytes(0x48, 0x89, 0xD0);
        EmitEpilogue();

        _code.MarkLabel(twoByteLabel);
        _code.WriteBytes(0x3D, 0xFF, 0x07, 0x00, 0x00);
        _code.EmitConditionalJump(0x87, threeByteLabel);
        _code.WriteBytes(0x48, 0x81, 0xFA);
        _code.WriteInt32(4094);
        _code.EmitConditionalJump(0x87, overflowLabel);
        _code.WriteBytes(0x41, 0x89, 0xC2);
        _code.WriteBytes(0x41, 0xC1, 0xEA, 0x06);
        _code.WriteBytes(0x41, 0x80, 0xCA, 0xC0);
        _code.WriteBytes(0x44, 0x88, 0x14, 0x11);
        _code.WriteBytes(0x83, 0xE0, 0x3F);
        _code.WriteBytes(0x0C, 0x80);
        _code.WriteBytes(0x88, 0x44, 0x11, 0x01);
        _code.WriteBytes(0x48, 0x83, 0xC2, 0x02);
        _code.WriteBytes(0x48, 0x89, 0xD0);
        EmitEpilogue();

        _code.MarkLabel(threeByteLabel);
        _code.WriteBytes(0x3D, 0xFF, 0xFF, 0x00, 0x00);
        _code.EmitConditionalJump(0x87, fourByteLabel);
        _code.WriteBytes(0x48, 0x81, 0xFA);
        _code.WriteInt32(4093);
        _code.EmitConditionalJump(0x87, overflowLabel);
        _code.WriteBytes(0x41, 0x89, 0xC2);
        _code.WriteBytes(0x41, 0xC1, 0xEA, 0x0C);
        _code.WriteBytes(0x41, 0x80, 0xCA, 0xE0);
        _code.WriteBytes(0x44, 0x88, 0x14, 0x11);
        _code.WriteBytes(0x41, 0x89, 0xC2);
        _code.WriteBytes(0x41, 0xC1, 0xEA, 0x06);
        _code.WriteBytes(0x41, 0x83, 0xE2, 0x3F);
        _code.WriteBytes(0x41, 0x80, 0xCA, 0x80);
        _code.WriteBytes(0x44, 0x88, 0x54, 0x11, 0x01);
        _code.WriteBytes(0x83, 0xE0, 0x3F);
        _code.WriteBytes(0x0C, 0x80);
        _code.WriteBytes(0x88, 0x44, 0x11, 0x02);
        _code.WriteBytes(0x48, 0x83, 0xC2, 0x03);
        _code.WriteBytes(0x48, 0x89, 0xD0);
        EmitEpilogue();

        _code.MarkLabel(fourByteLabel);
        _code.WriteBytes(0x48, 0x81, 0xFA);
        _code.WriteInt32(4092);
        _code.EmitConditionalJump(0x87, overflowLabel);
        _code.WriteBytes(0x41, 0x89, 0xC2);
        _code.WriteBytes(0x41, 0xC1, 0xEA, 0x12);
        _code.WriteBytes(0x41, 0x80, 0xCA, 0xF0);
        _code.WriteBytes(0x44, 0x88, 0x14, 0x11);
        _code.WriteBytes(0x41, 0x89, 0xC2);
        _code.WriteBytes(0x41, 0xC1, 0xEA, 0x0C);
        _code.WriteBytes(0x41, 0x83, 0xE2, 0x3F);
        _code.WriteBytes(0x41, 0x80, 0xCA, 0x80);
        _code.WriteBytes(0x44, 0x88, 0x54, 0x11, 0x01);
        _code.WriteBytes(0x41, 0x89, 0xC2);
        _code.WriteBytes(0x41, 0xC1, 0xEA, 0x06);
        _code.WriteBytes(0x41, 0x83, 0xE2, 0x3F);
        _code.WriteBytes(0x41, 0x80, 0xCA, 0x80);
        _code.WriteBytes(0x44, 0x88, 0x54, 0x11, 0x02);
        _code.WriteBytes(0x83, 0xE0, 0x3F);
        _code.WriteBytes(0x0C, 0x80);
        _code.WriteBytes(0x88, 0x44, 0x11, 0x03);
        _code.WriteBytes(0x48, 0x83, 0xC2, 0x04);
        _code.WriteBytes(0x48, 0x89, 0xD0);
        EmitEpilogue();

        _code.MarkLabel(overflowLabel);
        _code.WriteBytes(
            0x41,
            0xC7,
            0x01,
            0x01,
            0x00,
            0x00,
            0x00);
        _code.WriteBytes(0x48, 0x89, 0xD0);
        EmitEpilogue();
        EndFunction(RuntimeAppendUtf8, begin, frameSize);
    }

    private void EmitReadConsoleWordCall()
    {
        EmitLoadRcx(-24);
        _code.WriteBytes(0x48, 0x8D, 0x55, 0xD0);
        EmitMovR8DImmediate(1);
        _code.WriteBytes(0x4C, 0x8D, 0x4D, 0xD8);
        _code.WriteBytes(
            0x48,
            0xC7,
            0x44,
            0x24,
            0x20,
            0x00,
            0x00,
            0x00,
            0x00);
        _code.EmitCallImport("ReadConsoleW");
    }

    private void EmitAppendUtf8Call()
    {
        _code.WriteBytes(0x41, 0x89, 0xC0);
        EmitLoadRcx(-16);
        EmitLoadRdx(-32);
        _code.WriteBytes(0x4C, 0x8D, 0x4D, 0xC8);
        _code.EmitCall(RuntimeAppendUtf8);
        EmitStoreRax(-32);
    }

    private void EmitRuntimeReadI32()
    {
        const int frameSize = 32;
        int begin = BeginFunction(RuntimeReadI32, frameSize);
        string leadingLoopLabel = "runtime.read_i32.leading_loop";
        string leadingSpaceLabel = "runtime.read_i32.leading_space";
        string signLabel = "runtime.read_i32.sign";
        string positiveSignLabel = "runtime.read_i32.positive_sign";
        string ensureDigitLabel = "runtime.read_i32.ensure_digit";
        string parseLoopLabel = "runtime.read_i32.parse_loop";
        string positiveLimitLabel = "runtime.read_i32.positive_limit";
        string accumulateLabel = "runtime.read_i32.accumulate";
        string parsedLabel = "runtime.read_i32.parsed";
        string trailingLoopLabel = "runtime.read_i32.trailing_loop";
        string trailingSpaceLabel = "runtime.read_i32.trailing_space";
        string successLabel = "runtime.read_i32.success";
        string resultLabel = "runtime.read_i32.result";
        string invalidLabel = "runtime.read_i32.invalid";

        _code.EmitCall(RuntimeReadLine);
        _code.WriteBytes(0x48, 0x89, 0xC1);
        _code.WriteBytes(0x48, 0x8B, 0x50, 0xF8);
        _code.WriteBytes(0x45, 0x31, 0xC0);

        _code.MarkLabel(leadingLoopLabel);
        _code.WriteBytes(0x49, 0x39, 0xD0);
        _code.EmitConditionalJump(0x83, invalidLabel);
        EmitLoadR11ByteFromRcxR8();
        EmitAsciiSpaceTest(leadingSpaceLabel, signLabel);
        _code.MarkLabel(leadingSpaceLabel);
        _code.WriteBytes(0x49, 0xFF, 0xC0);
        _code.EmitJump(leadingLoopLabel);

        _code.MarkLabel(signLabel);
        _code.WriteBytes(0x45, 0x31, 0xC9);
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x2D);
        _code.EmitConditionalJump(0x85, positiveSignLabel);
        _code.WriteBytes(
            0x41,
            0xB9,
            0x01,
            0x00,
            0x00,
            0x00);
        _code.WriteBytes(0x49, 0xFF, 0xC0);
        _code.EmitJump(ensureDigitLabel);

        _code.MarkLabel(positiveSignLabel);
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x2B);
        _code.EmitConditionalJump(0x85, ensureDigitLabel);
        _code.WriteBytes(0x49, 0xFF, 0xC0);

        _code.MarkLabel(ensureDigitLabel);
        _code.WriteBytes(0x49, 0x39, 0xD0);
        _code.EmitConditionalJump(0x83, invalidLabel);
        EmitLoadR11ByteFromRcxR8();
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x30);
        _code.EmitConditionalJump(0x82, invalidLabel);
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x39);
        _code.EmitConditionalJump(0x87, invalidLabel);
        _code.WriteBytes(0x45, 0x31, 0xD2);

        _code.MarkLabel(parseLoopLabel);
        _code.WriteBytes(0x49, 0x39, 0xD0);
        _code.EmitConditionalJump(0x83, parsedLabel);
        EmitLoadR11ByteFromRcxR8();
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x30);
        _code.EmitConditionalJump(0x82, parsedLabel);
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x39);
        _code.EmitConditionalJump(0x87, parsedLabel);
        _code.WriteBytes(0x41, 0x83, 0xEB, 0x30);
        _code.WriteBytes(0x49, 0x81, 0xFA);
        _code.WriteInt32(214748364);
        _code.EmitConditionalJump(0x87, invalidLabel);
        _code.EmitConditionalJump(0x82, accumulateLabel);
        _code.WriteBytes(0x45, 0x85, 0xC9);
        _code.EmitConditionalJump(0x84, positiveLimitLabel);
        _code.WriteBytes(0x41, 0x83, 0xFB, 0x08);
        _code.EmitConditionalJump(0x87, invalidLabel);
        _code.EmitJump(accumulateLabel);

        _code.MarkLabel(positiveLimitLabel);
        _code.WriteBytes(0x41, 0x83, 0xFB, 0x07);
        _code.EmitConditionalJump(0x87, invalidLabel);

        _code.MarkLabel(accumulateLabel);
        _code.WriteBytes(0x4D, 0x6B, 0xD2, 0x0A);
        _code.WriteBytes(0x4D, 0x01, 0xDA);
        _code.WriteBytes(0x49, 0xFF, 0xC0);
        _code.EmitJump(parseLoopLabel);

        _code.MarkLabel(parsedLabel);
        _code.MarkLabel(trailingLoopLabel);
        _code.WriteBytes(0x49, 0x39, 0xD0);
        _code.EmitConditionalJump(0x83, successLabel);
        EmitLoadR11ByteFromRcxR8();
        EmitAsciiSpaceTest(trailingSpaceLabel, invalidLabel);
        _code.MarkLabel(trailingSpaceLabel);
        _code.WriteBytes(0x49, 0xFF, 0xC0);
        _code.EmitJump(trailingLoopLabel);

        _code.MarkLabel(successLabel);
        _code.WriteBytes(0x44, 0x89, 0xD0);
        _code.WriteBytes(0x45, 0x85, 0xC9);
        _code.EmitConditionalJump(0x84, resultLabel);
        _code.WriteBytes(0xF7, 0xD8);
        _code.MarkLabel(resultLabel);
        EmitEpilogue();

        _code.MarkLabel(invalidLabel);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(RuntimeReadI32, begin, frameSize);
    }

    private void EmitRuntimeReadBool()
    {
        const int frameSize = 32;
        int begin = BeginFunction(RuntimeReadBool, frameSize);
        string leadingLoopLabel = "runtime.read_bool.leading_loop";
        string leadingSpaceLabel = "runtime.read_bool.leading_space";
        string trailingStartLabel = "runtime.read_bool.trailing_start";
        string trailingLoopLabel = "runtime.read_bool.trailing_loop";
        string trailingSpaceLabel = "runtime.read_bool.trailing_space";
        string compareLabel = "runtime.read_bool.compare";
        string falseLabel = "runtime.read_bool.false";

        _code.EmitCall(RuntimeReadLine);
        _code.WriteBytes(0x48, 0x89, 0xC1);
        _code.WriteBytes(0x48, 0x8B, 0x50, 0xF8);
        _code.WriteBytes(0x45, 0x31, 0xC0);

        _code.MarkLabel(leadingLoopLabel);
        _code.WriteBytes(0x49, 0x39, 0xD0);
        _code.EmitConditionalJump(0x83, falseLabel);
        EmitLoadR11ByteFromRcxR8();
        EmitAsciiSpaceTest(leadingSpaceLabel, trailingStartLabel);
        _code.MarkLabel(leadingSpaceLabel);
        _code.WriteBytes(0x49, 0xFF, 0xC0);
        _code.EmitJump(leadingLoopLabel);

        _code.MarkLabel(trailingStartLabel);
        _code.WriteBytes(0x49, 0x89, 0xD1);
        _code.MarkLabel(trailingLoopLabel);
        _code.WriteBytes(0x4D, 0x39, 0xC1);
        _code.EmitConditionalJump(0x86, falseLabel);
        _code.WriteBytes(0x46, 0x0F, 0xB6, 0x5C, 0x09, 0xFF);
        EmitAsciiSpaceTest(trailingSpaceLabel, compareLabel);
        _code.MarkLabel(trailingSpaceLabel);
        _code.WriteBytes(0x49, 0xFF, 0xC9);
        _code.EmitJump(trailingLoopLabel);

        _code.MarkLabel(compareLabel);
        _code.WriteBytes(0x4C, 0x89, 0xC8);
        _code.WriteBytes(0x4C, 0x29, 0xC0);
        _code.WriteBytes(0x48, 0x83, 0xF8, 0x04);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(
            0x42,
            0x81,
            0x3C,
            0x01,
            0x74,
            0x72,
            0x75,
            0x65);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(
            0xB8,
            0x01,
            0x00,
            0x00,
            0x00);
        EmitEpilogue();

        _code.MarkLabel(falseLabel);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(RuntimeReadBool, begin, frameSize);
    }

    private void EmitLoadR11ByteFromRcxR8()
    {
        _code.WriteBytes(0x46, 0x0F, 0xB6, 0x1C, 0x01);
    }

    private void EmitAsciiSpaceTest(
        string spaceLabel,
        string nonSpaceLabel)
    {
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x20);
        _code.EmitConditionalJump(0x84, spaceLabel);
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x09);
        _code.EmitConditionalJump(0x82, nonSpaceLabel);
        _code.WriteBytes(0x41, 0x80, 0xFB, 0x0D);
        _code.EmitConditionalJump(0x86, spaceLabel);
        _code.EmitJump(nonSpaceLabel);
    }

    private void EmitRuntimeStringEqual()
    {
        const int frameSize = 16;
        int begin = BeginFunction(RuntimeStringEqual, frameSize);
        string loopLabel = "runtime.string_equal.loop";
        string trueLabel = "runtime.string_equal.true";
        string falseLabel = "runtime.string_equal.false";

        _code.WriteBytes(0x4C, 0x8B, 0x41, 0xF8);
        _code.WriteBytes(0x4C, 0x3B, 0x42, 0xF8);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(0x31, 0xC0);
        _code.MarkLabel(loopLabel);
        _code.WriteBytes(0x4C, 0x39, 0xC0);
        _code.EmitConditionalJump(0x84, trueLabel);
        _code.WriteBytes(0x44, 0x0F, 0xB6, 0x0C, 0x01);
        _code.WriteBytes(0x44, 0x0F, 0xB6, 0x14, 0x02);
        _code.WriteBytes(0x45, 0x38, 0xD1);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(0x48, 0xFF, 0xC0);
        _code.EmitJump(loopLabel);

        _code.MarkLabel(trueLabel);
        _code.WriteBytes(
            0xB8,
            0x01,
            0x00,
            0x00,
            0x00);
        EmitEpilogue();
        _code.MarkLabel(falseLabel);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
        EndFunction(RuntimeStringEqual, begin, frameSize);
    }

    private int BeginFunction(string label, int frameSize)
    {
        if (frameSize <= 0
            || frameSize % 16 != 0
            || frameSize > 4080)
        {
            throw new NativeImageException(
                "B5002",
                $"frame de `{label}` excede o limite do backend: "
                + $"{frameSize} bytes.");
        }

        _code.MarkLabel(label);
        int begin = _code.Position;
        _code.WriteByte(0x55);
        _code.WriteBytes(0x48, 0x89, 0xE5);
        _code.WriteBytes(0x48, 0x81, 0xEC);
        _code.WriteInt32(frameSize);
        return begin;
    }

    private void EndFunction(
        string label,
        int begin,
        int frameSize)
    {
        _functions.Add(
            new NativeFunctionRange(
                label,
                begin,
                _code.Position,
                frameSize));
    }

    private void EmitEpilogue()
    {
        _code.WriteBytes(0x48, 0x8D, 0x65, 0x00);
        _code.WriteByte(0x5D);
        _code.WriteByte(0xC3);
    }

    private void NormalizeRax(TypeSymbol type)
    {
        if (type == TypeSymbol.I32)
        {
            _code.WriteBytes(0x48, 0x63, 0xC0);
        }
        else if (type is not null
                 && type != TypeSymbol.Str
                 && type != TypeSymbol.Void)
        {
            _code.WriteBytes(0x89, 0xC0);
        }
    }

    private void EmitMovRaxImmediate(long value)
    {
        _code.WriteBytes(0x48, 0xB8);
        _code.WriteInt64(value);
    }

    private void EmitMovR8DImmediate(int value)
    {
        _code.WriteBytes(0x41, 0xB8);
        _code.WriteInt32(value);
    }

    private void EmitLoadRax(int displacement)
    {
        _code.WriteBytes(0x48, 0x8B, 0x85);
        _code.WriteInt32(displacement);
    }

    private void EmitLoadRaxFromRbp(int displacement) =>
        EmitLoadRax(displacement);

    private void EmitLoadRcx(int displacement)
    {
        _code.WriteBytes(0x48, 0x8B, 0x8D);
        _code.WriteInt32(displacement);
    }

    private void EmitLoadRdx(int displacement)
    {
        _code.WriteBytes(0x48, 0x8B, 0x95);
        _code.WriteInt32(displacement);
    }

    private void EmitLoadR8(int displacement)
    {
        _code.WriteBytes(0x4C, 0x8B, 0x85);
        _code.WriteInt32(displacement);
    }

    private void EmitLoadR9(int displacement)
    {
        _code.WriteBytes(0x4C, 0x8B, 0x8D);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreRax(int displacement)
    {
        _code.WriteBytes(0x48, 0x89, 0x85);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreRcx(int displacement)
    {
        _code.WriteBytes(0x48, 0x89, 0x8D);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreRdx(int displacement)
    {
        _code.WriteBytes(0x48, 0x89, 0x95);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreR8(int displacement)
    {
        _code.WriteBytes(0x4C, 0x89, 0x85);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreR9(int displacement)
    {
        _code.WriteBytes(0x4C, 0x89, 0x8D);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreRaxToRsp(int displacement)
    {
        _code.WriteBytes(0x48, 0x89, 0x84, 0x24);
        _code.WriteInt32(displacement);
    }

    private static string BlockLabel(
        int functionIndex,
        string blockName) =>
        $"user.{functionIndex}.block.{blockName}";

    private static int Align(int value, int alignment) =>
        checked((value + alignment - 1) / alignment * alignment);

    private sealed class StackLayout
    {
        private readonly Dictionary<IrVariable, int> _variables = [];
        private readonly int _temporaryBase;

        public StackLayout(IrFunction function)
        {
            int slot = 0;
            foreach (IrVariable parameter in function.Parameters)
            {
                _variables.Add(parameter, SlotDisplacement(slot++));
            }

            foreach (IrVariable local in function.Locals)
            {
                _variables.Add(local, SlotDisplacement(slot++));
            }

            _temporaryBase = slot;
            int maxTemporary = -1;
            int maxArguments = 0;
            bool callsStringComparison = false;

            foreach (IrBasicBlock block in function.Blocks)
            {
                foreach (IrInstruction instruction in block.Instructions)
                {
                    IrTemporary? target = instruction switch
                    {
                        IrConstantInstruction value => value.Target,
                        IrLoadInstruction value => value.Target,
                        IrUnaryInstruction value => value.Target,
                        IrBinaryInstruction value => value.Target,
                        IrCallInstruction value => value.Target,
                        _ => null,
                    };
                    if (target is not null)
                    {
                        maxTemporary = Math.Max(
                            maxTemporary,
                            target.Index);
                    }

                    if (instruction is IrCallInstruction call)
                    {
                        maxArguments = Math.Max(
                            maxArguments,
                            call.Arguments.Count);
                    }
                    else if (instruction is IrBinaryInstruction binary
                             && binary.Left.Type == TypeSymbol.Str)
                    {
                        callsStringComparison = true;
                    }
                }
            }

            int slotBytes = checked(
                (slot + maxTemporary + 1) * 8);
            int outgoingBytes =
                maxArguments > 0 || callsStringComparison
                    ? Align(
                        32 + Math.Max(0, maxArguments - 4) * 8,
                        16)
                    : 0;
            FrameSize = Align(
                Math.Max(16, checked(slotBytes + outgoingBytes)),
                16);
            if (FrameSize > 4080)
            {
                throw new NativeImageException(
                    "B5002",
                    $"função `@{function.Name}` exige frame de "
                    + $"{FrameSize} bytes; limite atual: 4080.");
            }
        }

        public int FrameSize { get; }

        public int VariableOffset(IrVariable variable)
        {
            if (!_variables.TryGetValue(variable, out int offset))
            {
                throw new NativeImageException(
                    "B5001",
                    $"slot de `{variable.Name}` não foi encontrado.");
            }

            return offset;
        }

        public int TemporaryOffset(IrTemporary temporary) =>
            SlotDisplacement(
                checked(_temporaryBase + temporary.Index));

        private static int SlotDisplacement(int slot) =>
            checked(-(slot + 1) * 8);
    }
}
