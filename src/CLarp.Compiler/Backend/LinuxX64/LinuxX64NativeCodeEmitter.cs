using System.Numerics;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Semantics;

namespace CLarp.Compiler.Backend.LinuxX64;

internal sealed class LinuxX64NativeCodeEmitter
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
    private const string RuntimeTrimAsciiSpace =
        "runtime.trim_ascii_space";
    private const string RuntimeStringEqual = "runtime.string_equal";

    private readonly IrProgram _program;
    private readonly LinuxX64CodeBuffer _code = new();
    private readonly LinuxNativeDataBuilder _data = new();
    private readonly Dictionary<string, string> _functionLabels =
        new(StringComparer.Ordinal);
    private string _runtimeEmptyString = null!;

    public LinuxX64NativeCodeEmitter(IrProgram program)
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
                throw new LinuxNativeImageException(
                    "B5101",
                    $"função nativa duplicada `@{function.Name}`.");
            }
        }
    }

    public LinuxNativeCodeEmission Emit()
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
        _runtimeEmptyString = _data.AddString(string.Empty);

        EmitEntryPoint();
        for (int index = 0;
             index < _program.Functions.Count;
             index++)
        {
            EmitFunction(_program.Functions[index], index);
        }

        EmitRuntimeWrite();
        EmitRuntimeTextWrapper(RuntimeWriteLine, fileDescriptor: 1);
        EmitRuntimeTextWrapper(RuntimeWriteError, fileDescriptor: 2);
        EmitRuntimeWriteBool();
        EmitRuntimeWriteI32();
        EmitRuntimeReadLine();
        EmitRuntimeTrimAsciiSpace();
        EmitRuntimeReadI32();
        EmitRuntimeReadBool();
        EmitRuntimeStringEqual();

        return new LinuxNativeCodeEmission(
            _code,
            _data,
            EntryPointLabel);
    }

    private void EmitEntryPoint()
    {
        _code.MarkLabel(EntryPointLabel);
        if (!_functionLabels.TryGetValue(
                "main",
                out string? mainLabel))
        {
            throw new LinuxNativeImageException(
                "B5101",
                "a IR não contém a função de entrada `main`.");
        }

        // _start is entered by the kernel, not by CALL. Establish the
        // System V stack alignment before calling the C Larp main.
        _code.WriteBytes(0x31, 0xED);
        _code.WriteBytes(0x48, 0x83, 0xE4, 0xF0);
        _code.EmitCall(mainLabel);
        _code.WriteBytes(0x89, 0xC7);
        _code.WriteBytes(0xB8, 0x3C, 0x00, 0x00, 0x00);
        _code.WriteBytes(0x0F, 0x05);
        _code.WriteBytes(0x0F, 0x0B);
    }

    private void EmitFunction(IrFunction function, int functionIndex)
    {
        var layout = new StackLayout(function);
        string functionLabel = _functionLabels[function.Name];
        BeginFunction(functionLabel, layout.FrameSize);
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
                    EmitStoreRdi(destination);
                    break;
                case 1:
                    EmitStoreRsi(destination);
                    break;
                case 2:
                    EmitStoreRdx(destination);
                    break;
                case 3:
                    EmitStoreRcx(destination);
                    break;
                case 4:
                    EmitStoreR8(destination);
                    break;
                case 5:
                    EmitStoreR9(destination);
                    break;
                default:
                    EmitLoadRax(
                        checked(16 + (index - 6) * 8));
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
                throw new LinuxNativeImageException(
                    "B5103",
                    $"instrução `{instruction.GetType().Name}` "
                    + "não é suportada pelo backend Linux x64.");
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
            throw new LinuxNativeImageException(
                "B5103",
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
                throw new LinuxNativeImageException(
                    "B5103",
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
                EmitDivision(binary.Left.Type, remainder: false);
                break;
            case IrBinaryOperator.Remainder:
                EmitDivision(binary.Left.Type, remainder: true);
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
                throw new LinuxNativeImageException(
                    "B5103",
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
            throw new LinuxNativeImageException(
                "B5103",
                $"operação `{binary.Operator}` não é válida para `str`.");
        }

        EmitLoadRdi(layout.TemporaryOffset(binary.Left));
        EmitLoadRsi(layout.TemporaryOffset(binary.Right));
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
                    EmitLoadRdi(source);
                    break;
                case 1:
                    EmitLoadRsi(source);
                    break;
                case 2:
                    EmitLoadRdx(source);
                    break;
                case 3:
                    EmitLoadRcx(source);
                    break;
                case 4:
                    EmitLoadR8(source);
                    break;
                case 5:
                    EmitLoadR9(source);
                    break;
                default:
                    EmitLoadRax(source);
                    EmitStoreRaxToRsp(
                        checked((index - 6) * 8));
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

            throw new LinuxNativeImageException(
                "B5101",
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
            _ => throw new LinuxNativeImageException(
                "B5103",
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
                throw new LinuxNativeImageException(
                    "B5103",
                    $"terminador `{terminator.GetType().Name}` "
                    + "não suportado.");
        }
    }

    private void EmitRuntimeWrite()
    {
        string loopLabel = "runtime.write.loop";
        string advancedLabel = "runtime.write.advanced";
        string doneLabel = "runtime.write.done";

        _code.MarkLabel(RuntimeWrite);
        _code.WriteBytes(0x49, 0x89, 0xFA);
        _code.WriteBytes(0x49, 0x89, 0xF0);
        _code.WriteBytes(0x41, 0x89, 0xD1);

        _code.MarkLabel(loopLabel);
        _code.WriteBytes(0x4D, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, doneLabel);
        _code.WriteBytes(0xB8, 0x01, 0x00, 0x00, 0x00);
        _code.WriteBytes(0x44, 0x89, 0xCF);
        _code.WriteBytes(0x4C, 0x89, 0xD6);
        _code.WriteBytes(0x4C, 0x89, 0xC2);
        _code.WriteBytes(0x0F, 0x05);
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, doneLabel);
        _code.EmitConditionalJump(0x8F, advancedLabel);
        _code.WriteBytes(0x83, 0xF8, 0xFC);
        _code.EmitConditionalJump(0x84, loopLabel);
        _code.EmitJump(doneLabel);

        _code.MarkLabel(advancedLabel);
        _code.WriteBytes(0x49, 0x01, 0xC2);
        _code.WriteBytes(0x49, 0x29, 0xC0);
        _code.EmitJump(loopLabel);

        _code.MarkLabel(doneLabel);
        _code.WriteBytes(0x31, 0xC0);
        _code.WriteByte(0xC3);
    }

    private void EmitRuntimeTextWrapper(
        string label,
        int fileDescriptor)
    {
        const int frameSize = 16;
        BeginFunction(label, frameSize);
        _code.WriteBytes(0x48, 0x8B, 0x77, 0xF8);
        EmitMovEdxImmediate(fileDescriptor);
        _code.EmitCall(RuntimeWrite);
        _code.EmitLeaRdiData("runtime.newline");
        _code.WriteBytes(0xBE, 0x01, 0x00, 0x00, 0x00);
        EmitMovEdxImmediate(fileDescriptor);
        _code.EmitCall(RuntimeWrite);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
    }

    private void EmitRuntimeWriteBool()
    {
        const int frameSize = 16;
        string falseLabel = "runtime.write_bool.false";
        string selectedLabel = "runtime.write_bool.selected";
        BeginFunction(RuntimeWriteBool, frameSize);
        _code.WriteBytes(0x85, 0xFF);
        _code.EmitConditionalJump(0x84, falseLabel);
        _code.EmitLeaRdiData("runtime.true");
        _code.WriteBytes(0xBE, 0x04, 0x00, 0x00, 0x00);
        _code.EmitJump(selectedLabel);
        _code.MarkLabel(falseLabel);
        _code.EmitLeaRdiData("runtime.false");
        _code.WriteBytes(0xBE, 0x05, 0x00, 0x00, 0x00);
        _code.MarkLabel(selectedLabel);
        EmitMovEdxImmediate(1);
        _code.EmitCall(RuntimeWrite);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
    }

    private void EmitRuntimeWriteI32()
    {
        const int frameSize = 48;
        string positiveLabel = "runtime.write_i32.positive";
        string loopLabel = "runtime.write_i32.loop";
        string writeLabel = "runtime.write_i32.write";

        BeginFunction(RuntimeWriteI32, frameSize);
        _code.WriteBytes(0x48, 0x63, 0xC7);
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
        _code.WriteBytes(0x4C, 0x8D, 0x55, 0xF0);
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
        _code.WriteBytes(0x4C, 0x89, 0xD7);
        _code.WriteBytes(0x4C, 0x89, 0xCE);
        EmitMovEdxImmediate(1);
        _code.EmitCall(RuntimeWrite);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
    }

    private void EmitRuntimeReadLine()
    {
        const int frameSize = 32;
        const int maximumInputBytes = 4096;
        const int mappingBytes = 8192;
        string loopLabel = "runtime.read_line.loop";
        string drainLabel = "runtime.read_line.drain";
        string readLabel = "runtime.read_line.read";
        string receivedLabel = "runtime.read_line.received";
        string discardedLabel = "runtime.read_line.discarded";
        string newlineLabel = "runtime.read_line.newline";
        string doneLabel = "runtime.read_line.done";
        string storeLengthLabel = "runtime.read_line.store_length";
        string failureLabel = "runtime.read_line.failure";

        BeginFunction(RuntimeReadLine, frameSize);

        // mmap(NULL, 8192, PROT_READ | PROT_WRITE,
        //      MAP_PRIVATE | MAP_ANONYMOUS, -1, 0)
        _code.WriteBytes(0xB8, 0x09, 0x00, 0x00, 0x00);
        _code.WriteBytes(0x31, 0xFF);
        _code.WriteByte(0xBE);
        _code.WriteInt32(mappingBytes);
        _code.WriteBytes(0xBA, 0x03, 0x00, 0x00, 0x00);
        _code.WriteBytes(
            0x41,
            0xBA,
            0x22,
            0x00,
            0x00,
            0x00);
        _code.WriteBytes(
            0x49,
            0xC7,
            0xC0,
            0xFF,
            0xFF,
            0xFF,
            0xFF);
        _code.WriteBytes(0x45, 0x31, 0xC9);
        _code.WriteBytes(0x0F, 0x05);
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x88, failureLabel);
        EmitStoreRax(-8);
        _code.WriteBytes(0x31, 0xC0);
        EmitStoreRax(-16);
        EmitStoreRax(-32);
        _code.WriteBytes(0x45, 0x31, 0xC0);

        _code.MarkLabel(loopLabel);
        EmitLoadRcx(-16);
        _code.WriteBytes(0x48, 0x81, 0xF9);
        _code.WriteInt32(maximumInputBytes);
        _code.EmitConditionalJump(0x83, drainLabel);
        EmitLoadRsi(-8);
        _code.WriteBytes(0x48, 0x8D, 0x74, 0x0E, 0x08);
        _code.EmitJump(readLabel);

        _code.MarkLabel(drainLabel);
        _code.WriteBytes(0x48, 0x8D, 0xB5);
        _code.WriteInt32(-24);

        _code.MarkLabel(readLabel);
        _code.WriteBytes(0x31, 0xC0);
        _code.WriteBytes(0x31, 0xFF);
        _code.WriteBytes(0xBA, 0x01, 0x00, 0x00, 0x00);
        _code.WriteBytes(0x0F, 0x05);
        _code.WriteBytes(0x48, 0x83, 0xF8, 0x01);
        _code.EmitConditionalJump(0x84, receivedLabel);
        _code.WriteBytes(0x83, 0xF8, 0xFC);
        _code.EmitConditionalJump(0x84, loopLabel);
        _code.EmitJump(doneLabel);

        _code.MarkLabel(receivedLabel);
        _code.WriteBytes(0x0F, 0xB6, 0x06);
        _code.WriteBytes(0x83, 0xF8, 0x0A);
        _code.EmitConditionalJump(0x84, newlineLabel);
        EmitLoadRcx(-16);
        _code.WriteBytes(0x48, 0x81, 0xF9);
        _code.WriteInt32(maximumInputBytes);
        _code.EmitConditionalJump(0x83, discardedLabel);
        _code.WriteBytes(0x48, 0xFF, 0xC1);
        EmitStoreRcx(-16);
        _code.EmitJump(loopLabel);

        _code.MarkLabel(discardedLabel);
        _code.WriteBytes(
            0x48,
            0xC7,
            0xC0,
            0x01,
            0x00,
            0x00,
            0x00);
        EmitStoreRax(-32);
        _code.EmitJump(loopLabel);

        _code.MarkLabel(newlineLabel);
        _code.WriteBytes(
            0x41,
            0xB8,
            0x01,
            0x00,
            0x00,
            0x00);

        _code.MarkLabel(doneLabel);
        EmitLoadRdx(-8);
        EmitLoadRcx(-16);
        _code.WriteBytes(0x45, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, storeLengthLabel);
        EmitLoadRax(-32);
        _code.WriteBytes(0x48, 0x85, 0xC0);
        _code.EmitConditionalJump(0x85, storeLengthLabel);
        _code.WriteBytes(0x48, 0x85, 0xC9);
        _code.EmitConditionalJump(0x84, storeLengthLabel);
        _code.WriteBytes(0x80, 0x7C, 0x0A, 0x07, 0x0D);
        _code.EmitConditionalJump(0x85, storeLengthLabel);
        _code.WriteBytes(0x48, 0xFF, 0xC9);

        _code.MarkLabel(storeLengthLabel);
        _code.WriteBytes(0x48, 0x89, 0x0A);
        _code.WriteBytes(0x48, 0x8D, 0x42, 0x08);
        EmitEpilogue();

        _code.MarkLabel(failureLabel);
        _code.EmitLeaRaxData(_runtimeEmptyString);
        EmitEpilogue();
    }

    private void EmitRuntimeTrimAsciiSpace()
    {
        const int frameSize = 16;
        string leadingLabel = "runtime.trim_ascii_space.leading";
        string leadingAdvanceLabel =
            "runtime.trim_ascii_space.leading_advance";
        string trailingLabel = "runtime.trim_ascii_space.trailing";
        string trailingAdvanceLabel =
            "runtime.trim_ascii_space.trailing_advance";
        string doneLabel = "runtime.trim_ascii_space.done";

        BeginFunction(RuntimeTrimAsciiSpace, frameSize);
        _code.WriteBytes(0x48, 0x89, 0xF8);
        _code.WriteBytes(0x48, 0x8B, 0x57, 0xF8);

        _code.MarkLabel(leadingLabel);
        _code.WriteBytes(0x48, 0x85, 0xD2);
        _code.EmitConditionalJump(0x84, doneLabel);
        _code.WriteBytes(0x0F, 0xB6, 0x08);
        _code.WriteBytes(0x80, 0xF9, 0x20);
        _code.EmitConditionalJump(0x84, leadingAdvanceLabel);
        _code.WriteBytes(0x80, 0xF9, 0x09);
        _code.EmitConditionalJump(0x82, trailingLabel);
        _code.WriteBytes(0x80, 0xF9, 0x0D);
        _code.EmitConditionalJump(0x86, leadingAdvanceLabel);
        _code.EmitJump(trailingLabel);

        _code.MarkLabel(leadingAdvanceLabel);
        _code.WriteBytes(0x48, 0xFF, 0xC0);
        _code.WriteBytes(0x48, 0xFF, 0xCA);
        _code.EmitJump(leadingLabel);

        _code.MarkLabel(trailingLabel);
        _code.WriteBytes(0x48, 0x85, 0xD2);
        _code.EmitConditionalJump(0x84, doneLabel);
        _code.WriteBytes(0x0F, 0xB6, 0x4C, 0x10, 0xFF);
        _code.WriteBytes(0x80, 0xF9, 0x20);
        _code.EmitConditionalJump(0x84, trailingAdvanceLabel);
        _code.WriteBytes(0x80, 0xF9, 0x09);
        _code.EmitConditionalJump(0x82, doneLabel);
        _code.WriteBytes(0x80, 0xF9, 0x0D);
        _code.EmitConditionalJump(0x86, trailingAdvanceLabel);
        _code.EmitJump(doneLabel);

        _code.MarkLabel(trailingAdvanceLabel);
        _code.WriteBytes(0x48, 0xFF, 0xCA);
        _code.EmitJump(trailingLabel);

        _code.MarkLabel(doneLabel);
        EmitEpilogue();
    }

    private void EmitRuntimeReadI32()
    {
        const int frameSize = 16;
        string plusLabel = "runtime.read_i32.plus";
        string digitsLabel = "runtime.read_i32.digits";
        string loopLabel = "runtime.read_i32.loop";
        string accumulateLabel = "runtime.read_i32.accumulate";
        string doneLabel = "runtime.read_i32.done";
        string invalidLabel = "runtime.read_i32.invalid";

        BeginFunction(RuntimeReadI32, frameSize);
        _code.EmitCall(RuntimeReadLine);
        _code.WriteBytes(0x48, 0x89, 0xC7);
        _code.EmitCall(RuntimeTrimAsciiSpace);
        _code.WriteBytes(0x48, 0x85, 0xD2);
        _code.EmitConditionalJump(0x84, invalidLabel);
        _code.WriteBytes(0x48, 0x89, 0xC6);
        _code.WriteBytes(0x48, 0x89, 0xD1);
        _code.WriteBytes(0x45, 0x31, 0xC0);
        _code.WriteBytes(0x0F, 0xB6, 0x06);
        _code.WriteBytes(0x83, 0xF8, 0x2B);
        _code.EmitConditionalJump(0x84, plusLabel);
        _code.WriteBytes(0x83, 0xF8, 0x2D);
        _code.EmitConditionalJump(0x85, digitsLabel);
        _code.WriteBytes(
            0x41,
            0xB8,
            0x01,
            0x00,
            0x00,
            0x00);

        _code.MarkLabel(plusLabel);
        _code.WriteBytes(0x48, 0xFF, 0xC6);
        _code.WriteBytes(0x48, 0xFF, 0xC9);
        _code.EmitConditionalJump(0x84, invalidLabel);

        _code.MarkLabel(digitsLabel);
        _code.WriteBytes(0x45, 0x31, 0xC9);

        _code.MarkLabel(loopLabel);
        _code.WriteBytes(0x0F, 0xB6, 0x06);
        _code.WriteBytes(0x83, 0xE8, 0x30);
        _code.WriteBytes(0x83, 0xF8, 0x09);
        _code.EmitConditionalJump(0x87, invalidLabel);
        _code.WriteBytes(0x41, 0x81, 0xF9);
        _code.WriteInt32(214748364);
        _code.EmitConditionalJump(0x87, invalidLabel);
        _code.EmitConditionalJump(0x82, accumulateLabel);
        _code.WriteBytes(
            0x41,
            0xBA,
            0x07,
            0x00,
            0x00,
            0x00);
        _code.WriteBytes(0x45, 0x01, 0xC2);
        _code.WriteBytes(0x44, 0x39, 0xD0);
        _code.EmitConditionalJump(0x87, invalidLabel);

        _code.MarkLabel(accumulateLabel);
        _code.WriteBytes(0x45, 0x6B, 0xC9, 0x0A);
        _code.WriteBytes(0x41, 0x01, 0xC1);
        _code.WriteBytes(0x48, 0xFF, 0xC6);
        _code.WriteBytes(0x48, 0xFF, 0xC9);
        _code.EmitConditionalJump(0x85, loopLabel);
        _code.WriteBytes(0x44, 0x89, 0xC8);
        _code.WriteBytes(0x45, 0x85, 0xC0);
        _code.EmitConditionalJump(0x84, doneLabel);
        _code.WriteBytes(0xF7, 0xD8);

        _code.MarkLabel(doneLabel);
        EmitEpilogue();

        _code.MarkLabel(invalidLabel);
        _code.WriteBytes(0x31, 0xC0);
        EmitEpilogue();
    }

    private void EmitRuntimeReadBool()
    {
        const int frameSize = 16;
        string falseCandidateLabel =
            "runtime.read_bool.false_candidate";
        string trueLabel = "runtime.read_bool.true";
        string falseLabel = "runtime.read_bool.false";

        BeginFunction(RuntimeReadBool, frameSize);
        _code.EmitCall(RuntimeReadLine);
        _code.WriteBytes(0x48, 0x89, 0xC7);
        _code.EmitCall(RuntimeTrimAsciiSpace);
        _code.WriteBytes(0x48, 0x83, 0xFA, 0x04);
        _code.EmitConditionalJump(0x85, falseCandidateLabel);
        _code.WriteBytes(0x81, 0x38);
        _code.WriteInt32(0x65757274);
        _code.EmitConditionalJump(0x84, trueLabel);
        _code.EmitJump(falseLabel);

        _code.MarkLabel(falseCandidateLabel);
        _code.WriteBytes(0x48, 0x83, 0xFA, 0x05);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(0x81, 0x38);
        _code.WriteInt32(0x736C6166);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(0x80, 0x78, 0x04, 0x65);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.EmitJump(falseLabel);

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
    }

    private void EmitRuntimeStringEqual()
    {
        const int frameSize = 16;
        string loopLabel = "runtime.string_equal.loop";
        string trueLabel = "runtime.string_equal.true";
        string falseLabel = "runtime.string_equal.false";

        BeginFunction(RuntimeStringEqual, frameSize);
        _code.WriteBytes(0x4C, 0x8B, 0x47, 0xF8);
        _code.WriteBytes(0x4C, 0x3B, 0x46, 0xF8);
        _code.EmitConditionalJump(0x85, falseLabel);
        _code.WriteBytes(0x31, 0xC0);

        _code.MarkLabel(loopLabel);
        _code.WriteBytes(0x4C, 0x39, 0xC0);
        _code.EmitConditionalJump(0x84, trueLabel);
        _code.WriteBytes(0x44, 0x0F, 0xB6, 0x0C, 0x07);
        _code.WriteBytes(0x44, 0x0F, 0xB6, 0x14, 0x06);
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
    }

    private void BeginFunction(string label, int frameSize)
    {
        if (frameSize <= 0
            || frameSize % 16 != 0
            || frameSize > 4080)
        {
            throw new LinuxNativeImageException(
                "B5102",
                $"frame de `{label}` excede o limite do backend: "
                + $"{frameSize} bytes.");
        }

        _code.MarkLabel(label);
        _code.WriteByte(0x55);
        _code.WriteBytes(0x48, 0x89, 0xE5);
        _code.WriteBytes(0x48, 0x81, 0xEC);
        _code.WriteInt32(frameSize);
    }

    private void EmitEpilogue()
    {
        _code.WriteBytes(0x48, 0x89, 0xEC);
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

    private void EmitMovEdxImmediate(int value)
    {
        _code.WriteByte(0xBA);
        _code.WriteInt32(value);
    }

    private void EmitLoadRax(int displacement)
    {
        _code.WriteBytes(0x48, 0x8B, 0x85);
        _code.WriteInt32(displacement);
    }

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

    private void EmitLoadRdi(int displacement)
    {
        _code.WriteBytes(0x48, 0x8B, 0xBD);
        _code.WriteInt32(displacement);
    }

    private void EmitLoadRsi(int displacement)
    {
        _code.WriteBytes(0x48, 0x8B, 0xB5);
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

    private void EmitStoreRdi(int displacement)
    {
        _code.WriteBytes(0x48, 0x89, 0xBD);
        _code.WriteInt32(displacement);
    }

    private void EmitStoreRsi(int displacement)
    {
        _code.WriteBytes(0x48, 0x89, 0xB5);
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
            int stackArguments = Math.Max(0, maxArguments - 6);
            int outgoingBytes =
                maxArguments > 0 || callsStringComparison
                    ? Align(stackArguments * 8, 16)
                    : 0;
            FrameSize = Align(
                Math.Max(16, checked(slotBytes + outgoingBytes)),
                16);
            if (FrameSize > 4080)
            {
                throw new LinuxNativeImageException(
                    "B5102",
                    $"função `@{function.Name}` exige frame de "
                    + $"{FrameSize} bytes; limite atual: 4080.");
            }
        }

        public int FrameSize { get; }

        public int VariableOffset(IrVariable variable)
        {
            if (!_variables.TryGetValue(variable, out int offset))
            {
                throw new LinuxNativeImageException(
                    "B5101",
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
