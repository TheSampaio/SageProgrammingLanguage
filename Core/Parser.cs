using Sage.Ast;
using Sage.Enums;
using Sage.Interfaces;
using Sage.Utilities;

namespace Sage.Core
{
    /// <summary>
    /// Performs syntax analysis (parsing) on a stream of Sage tokens.
    /// Implements a Recursive Descent Parser to construct an Abstract Syntax Tree (AST).
    /// </summary>
    /// <param name="tokens">The list of tokens produced by the Lexer.</param>
    /// <param name="fileName">The name of the source file being parsed (for error reporting).</param>
    public class Parser(List<Token> tokens, string fileName) : IParser
    {
        private readonly List<Token> _tokens = tokens;
        private readonly string _fileName = fileName;
        private int _pos = 0;

        /// <summary>Gets the current token in the stream without consuming it.</summary>
        private Token Current => _pos < _tokens.Count ? _tokens[_pos] : _tokens[^1];

        /// <summary>
        /// Helper method to initialize an AST node with its source code location.
        /// </summary>
        private static T CreateNode<T>(T node, Token token) where T : AstNode
        {
            node.Line = token.Line;
            node.Column = token.Column;
            return node;
        }

        /// <summary>
        /// Ensures the current token matches the expected type and consumes it.
        /// </summary>
        /// <exception cref="CompilerException">Thrown if the current token does not match the expected type.</exception>
        private Token Consume(TokenType type, string errorMessage = "")
        {
            if (Current.Type == type)
            {
                var t = Current;
                _pos++;
                return t;
            }

            string msg = string.IsNullOrEmpty(errorMessage)
                ? $"Expected {type} but found {Current.Type} ('{Current.Value}')"
                : errorMessage;

            throw new CompilerException(Current, "S001", msg);
        }

        /// <summary>
        /// Checks if the current token matches the given type. If so, consumes it and returns true.
        /// </summary>
        private bool Match(TokenType type)
        {
            if (Current.Type == type)
            {
                _pos++;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Checks if the current token represents a known data type.
        /// This is used to detect the start of a Variable Declaration.
        /// </summary>
        /// <summary>
        /// Checks if the current token represents a known data type.
        /// Based strictly on Sage.Enums.TokenType.
        /// </summary>
        private bool IsType(Token token)
        {
            return token.Type is
                // Signed Integers
                TokenType.Type_I8 or TokenType.Type_I16 or TokenType.Type_I32 or TokenType.Type_I64 or
                // Unsigned Integers
                TokenType.Type_U8 or TokenType.Type_U16 or TokenType.Type_U32 or TokenType.Type_U64 or
                // Floating Point
                TokenType.Type_F32 or TokenType.Type_F64 or
                // Boolean & Text & Void
                TokenType.Type_B8 or
                TokenType.Type_C8 or TokenType.Type_C16 or TokenType.Type_C32 or
                TokenType.Type_Str or
                TokenType.Type_Void;
        }

        /// <summary>
        /// Entry point of the parser. Processes the token stream into a <see cref="ProgramNode"/>.
        /// </summary>
        public ProgramNode Parse()
        {
            var program = new ProgramNode { Line = 1, Column = 1 };
            while (Current.Type != TokenType.EndOfFile)
            {
                if (Current.Type == TokenType.Keyword_Module)
                    program.Statements.Add(ParseModule());
                else
                    program.Statements.Add(ParseStatement());
            }
            return program;
        }

        /// <summary>Parses a module definition and its internal functions.</summary>
        private ModuleNode ParseModule()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_Module);
            string name = Consume(TokenType.Identifier).Value;
            Consume(TokenType.OpenBrace);

            var module = CreateNode(new ModuleNode(name), startToken);

            while (Current.Type != TokenType.CloseBrace && Current.Type != TokenType.EndOfFile)
            {
                // 'unsafe' inside a module always introduces an unsafe function (modules hold no statements).
                if (Current.Type == TokenType.Keyword_Func || Current.Type == TokenType.Keyword_Unsafe || IsMethodModifier(0))
                {
                    module.Members.Add(ParseFunction(module.Name));
                }
                else if (Current.Type == TokenType.Keyword_Extern)
                {
                    module.Members.Add(ParseExternBlock());
                }
                else
                {
                    throw new CompilerException(Current, "S002", "Only functions and extern blocks are supported in modules.");
                }
            }

            Consume(TokenType.CloseBrace);
            return module;
        }

        /// <summary>
        /// Parses an FFI block: extern alias("header") { ... }
        /// </summary>
        private ExternBlockNode ParseExternBlock()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_Extern);

            // 'cpp' is contextual: 'extern cpp alias(...)' versus a C block whose alias is 'cpp'.
            bool isCpp = Current.Type == TokenType.Identifier && Current.Value == "cpp" &&
                _pos + 1 < _tokens.Count && _tokens[_pos + 1].Type == TokenType.Identifier;
            if (isCpp) _pos++;

            // 1. Alias (namespace local)
            string alias = Consume(TokenType.Identifier).Value;

            // 2. Header File ("stdio.h"), plus an optional link library ("ws2_32").
            Consume(TokenType.OpenParen);
            string header = Consume(TokenType.String).Value;
            string? library = null;
            if (Match(TokenType.Comma))
            {
                library = Consume(TokenType.String, "Expected a link-library name string after ','.").Value;
            }
            Consume(TokenType.CloseParen);

            Consume(TokenType.OpenBrace);

            var declarations = new List<AstNode>();
            var sources = new List<string>();

            while (Current.Type != TokenType.CloseBrace && Current.Type != TokenType.EndOfFile)
            {
                // Project native source: 'source "counter.cpp";' — compiled and linked with this binding.
                if (Current.Type == TokenType.Identifier && Current.Value == "source")
                {
                    _pos++; // consume 'source'
                    sources.Add(Consume(TokenType.String, "Expected a native source path string after 'source'.").Value);
                    Consume(TokenType.Semicolon, "Native source declarations end with ';'.");
                    continue;
                }
                if (Current.Type == TokenType.Identifier && Current.Value == "resource")
                {
                    var resourceToken = Current;
                    _pos++;
                    string name = Consume(TokenType.Identifier, "Expected a Sage resource type name.").Value;
                    Consume(TokenType.Colon);
                    string nativeType = ConsumeType();
                    var dropToken = Consume(TokenType.Identifier, "Expected 'drop' before the native destructor.");
                    if (dropToken.Value != "drop")
                        throw new CompilerException(dropToken, "S001", "Expected 'drop' before the native destructor.");
                    string destructor = Consume(TokenType.Identifier, "Expected a native destructor name.").Value;
                    Consume(TokenType.Semicolon);
                    declarations.Add(CreateNode(new NativeResourceDeclarationNode(name, nativeType, destructor), resourceToken));
                    continue;
                }
                // Opaque C type: 'type FILE;' — introduces a named C type without a Sage-side layout.
                // 'type' is a contextual keyword recognized only inside extern blocks.
                if (!isCpp && Current.Type == TokenType.Identifier && Current.Value == "type")
                {
                    _pos++; // consume 'type'
                    string typeName = Consume(TokenType.Identifier, "Expected an opaque type name after 'type'.").Value;
                    Consume(TokenType.Semicolon, "Opaque type declarations end with ';'.");
                    declarations.Add(CreateNode(new ExternTypeNode(typeName), startToken));
                    continue;
                }
                // C++ class handle: 'class Counter = demo::Counter;' — an opaque handle the adapters convert.
                if (isCpp && Current.Type == TokenType.Identifier && Current.Value == "class")
                {
                    var classToken = Current;
                    _pos++; // consume 'class'
                    string typeName = Consume(TokenType.Identifier, "Expected a Sage handle name after 'class'.").Value;
                    Consume(TokenType.Equals, "A C++ class handle requires '= qualified::Type'.");
                    string cppClass = ParseCppTarget();
                    Consume(TokenType.Semicolon, "C++ class handle declarations end with ';'.");
                    declarations.Add(CreateNode(new ExternTypeNode(typeName, cppClass), classToken));
                    continue;
                }

                var funcToken = Current;
                if (Match(TokenType.Keyword_Func))
                {
                    // The extern function is registered by the SemanticAnalyzer as alias::funcName.
                    string funcName = Consume(TokenType.Identifier).Value;
                    var parameters = ParseParameterList();
                    Consume(TokenType.Colon);
                    string retType = ConsumeType();
                    // C++ targets are never inferred from the Sage name: each declaration names its binding.
                    CppBinding? binding = null;
                    if (isCpp)
                    {
                        Consume(TokenType.Equals, "An extern cpp function requires '= target', '= .member', '= new', or '= delete'.");
                        binding = ParseCppBinding();
                    }
                    Consume(TokenType.Semicolon); // Externs have no body.

                    var funcNode = new FunctionDeclarationNode(funcName, retType, parameters, null!, alias)
                    {
                        IsExtern = true,
                        CppBinding = binding
                    };
                    declarations.Add(CreateNode(funcNode, isCpp ? funcToken : startToken));
                }
                else
                {
                    throw new CompilerException(Current, "S006", isCpp
                        ? "Only 'func', 'class', 'resource', and 'source' declarations are allowed inside extern cpp blocks."
                        : "Only 'func', 'type', 'resource', and 'source' declarations are allowed inside extern blocks.");
                }
            }

            Consume(TokenType.CloseBrace);
            return CreateNode(new ExternBlockNode(alias, header, declarations, library, isCpp, sources), startToken);
        }

        /// <summary>
        /// Parses the right-hand side of an extern cpp function: a target, <c>.member</c>, <c>new</c>, or <c>delete</c>,
        /// optionally followed by <c>catch</c> to make exceptions recoverable. <c>catch</c> alone and <c>catch.message</c>
        /// bind the failure queries; <c>catch</c> is a reserved C++ word, so it never names a target.
        /// </summary>
        private CppBinding ParseCppBinding()
        {
            if (IsCatchWord())
            {
                _pos++;
                if (!Match(TokenType.Dot)) return new CppBinding(CppBindingKind.FailureStatus);
                var member = Consume(TokenType.Identifier, "Expected 'message' after 'catch.'.");
                if (member.Value != "message") throw new CompilerException(member, "S001", "Expected 'message' after 'catch.'.");
                return new CppBinding(CppBindingKind.FailureMessage);
            }
            var binding = ParseCppBindingTarget();
            if (!IsCatchWord()) return binding;
            _pos++;
            return new CppBinding(binding.Kind, binding.Target, recoverable: true);
        }

        private bool IsCatchWord() => Current.Type == TokenType.Identifier && Current.Value == "catch";

        private CppBinding ParseCppBindingTarget()
        {
            if (Match(TokenType.Keyword_New)) return new CppBinding(CppBindingKind.Constructor);
            if (Match(TokenType.Keyword_Delete)) return new CppBinding(CppBindingKind.Destructor);
            if (Match(TokenType.Dot))
                return new CppBinding(CppBindingKind.Method, Consume(TokenType.Identifier, "Expected a member function name after '.'.").Value);
            return new CppBinding(CppBindingKind.Function, ParseCppTarget());
        }

        /// <summary>
        /// Parses a qualified C++ name (<c>demo::add</c>) or a string literal for names the Sage lexer
        /// cannot express, such as explicit template instances (<c>"demo::max&lt;int&gt;"</c>).
        /// The string form is validated semantically before it reaches generated C++.
        /// </summary>
        private string ParseCppTarget()
        {
            if (Current.Type == TokenType.String) return Consume(TokenType.String).Value;
            string target = Consume(TokenType.Identifier, "Expected a qualified C++ name.").Value;
            while (Match(TokenType.DoubleColon)) target += "::" + Consume(TokenType.Identifier, "Expected a name after '::'.").Value;
            return target;
        }

        /// <summary>Parses a single statement or declaration.</summary>
        private AstNode ParseStatement()
        {
            var startToken = Current;

            // 1. Import directive
            if (Match(TokenType.Keyword_Use))
            {
                string name = Consume(TokenType.Identifier).Value;
                Consume(TokenType.Semicolon);
                return CreateNode(new UseNode(name), startToken);
            }

            // 2. Function definition / top-level FFI block
            if (IsMethodModifier(0) || (Current.Type == TokenType.Keyword_Unsafe && IsMethodModifier(1)))
                throw new CompilerException(Current, "S157", "A 'method func' must be declared inside a module.");
            if (Current.Type == TokenType.Keyword_Func) return ParseFunction("");
            if (Current.Type == TokenType.Keyword_Extern) return ParseExternBlock();

            // 2b. Unsafe: either an 'unsafe { }' block or an 'unsafe func' definition.
            if (Current.Type == TokenType.Keyword_Unsafe)
            {
                var next = _pos + 1 < _tokens.Count ? _tokens[_pos + 1] : _tokens[^1];
                return next.Type == TokenType.Keyword_Func ? ParseFunction("") : ParseUnsafeBlock();
            }

            // 3. Control Flow
            if (Current.Type == TokenType.Keyword_If) return ParseIf();
            if (Current.Type == TokenType.Keyword_While) return ParseWhile();
            if (Current.Type == TokenType.Keyword_For) return ParseFor();

            if (Match(TokenType.Keyword_Return))
            {
                var expr = ParseExpression();
                Consume(TokenType.Semicolon);
                return CreateNode(new ReturnNode(expr), startToken);
            }

            // Releases a safe heap reference obtained from 'new'.
            if (Match(TokenType.Keyword_Delete))
            {
                var target = ParseExpression();
                Consume(TokenType.Semicolon);
                return CreateNode(new DeleteNode(target), startToken);
            }

            if (Current.Type == TokenType.Keyword_Struct) return ParseStructDeclaration();

            // 4. Variable Declaration
            // Verifica se começa com 'var' ou 'const'
            if (Current.Type == TokenType.Keyword_Var || Current.Type == TokenType.Keyword_Const)
            {
                return ParseVariableDeclaration();
            }

            // 5. Expression Statement (Assignments, Calls)
            // Ex: x = 1; (Assignment usa Equals, mas é parseado dentro de ParseExpression -> ParseAssignment)
            var expression = ParseExpression();
            Consume(TokenType.Semicolon);
            return CreateNode(new ExpressionStatementNode(expression), startToken);
        }

        /// <summary>Parses an 'if' statement, including optional 'else' blocks.</summary>
        private IfNode ParseIf()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_If);
            Consume(TokenType.OpenParen);
            var condition = ParseExpression();
            Consume(TokenType.CloseParen);

            var thenBranch = ParseBlock();
            AstNode? elseBranch = null;

            if (Match(TokenType.Keyword_Else))
            {
                // Support to 'else if' recursive
                if (Current.Type == TokenType.Keyword_If)
                {
                    elseBranch = ParseIf();
                }
                else
                {
                    elseBranch = ParseBlock();
                }
            }

            return CreateNode(new IfNode(condition, thenBranch, elseBranch), startToken);
        }

        /// <summary>Parses a 'while' loop.</summary>
        private WhileNode ParseWhile()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_While);
            Consume(TokenType.OpenParen);
            var condition = ParseExpression();
            Consume(TokenType.CloseParen);

            var body = ParseBlock();
            return CreateNode(new WhileNode(condition, body), startToken);
        }

        /// <summary>Parses a 'for' loop: for(init; condition; increment) { ... }</summary>
        private ForNode ParseFor()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_For);
            Consume(TokenType.OpenParen);

            // 1. Initializer (can be empty, a declaration, or an expression)
            AstNode? initializer = null;
            if (Current.Type != TokenType.Semicolon)
            {
                // FIX: Check for 'var' or 'const' instead of IsType
                if (Current.Type == TokenType.Keyword_Var || Current.Type == TokenType.Keyword_Const)
                {
                    initializer = ParseVariableDeclaration();
                    // Note: ParseVariableDeclaration() already consumes the trailing ';'
                }
                else
                {
                    initializer = ParseExpression();
                    Consume(TokenType.Semicolon);
                }
            }
            else
            {
                Consume(TokenType.Semicolon); // Empty initializer
            }

            // 2. Condition
            AstNode? condition = null;
            if (Current.Type != TokenType.Semicolon)
            {
                condition = ParseExpression();
            }
            Consume(TokenType.Semicolon);

            // 3. Increment
            AstNode? increment = null;
            if (Current.Type != TokenType.CloseParen)
            {
                increment = ParseExpression();
            }
            Consume(TokenType.CloseParen);

            var body = ParseBlock();

            return CreateNode(new ForNode(initializer, condition, increment, body), startToken);
        }

        /// <summary>
        /// Parses a variable declaration: var name: type = value;
        /// </summary>
        private VariableDeclarationNode ParseVariableDeclaration()
        {
            var startToken = Current;
            bool isConstant = false;

            // 1. Consume Keyword (var / const)
            if (Match(TokenType.Keyword_Const))
            {
                isConstant = true;
            }
            else
            {
                Consume(TokenType.Keyword_Var, "Expected 'var' or 'const'.");
            }

            // 2. Identifier Name
            string name = Consume(TokenType.Identifier).Value;

            // 3. Type Annotation
            Consume(TokenType.Colon, "Expected ':' after variable name.");
            string type = ConsumeType(); // Retorna "str", "i32", "none*", etc.

            // 4. Initializer
            AstNode? initializer = null;
            if (Match(TokenType.Equals))
            {
                initializer = ParseExpression();
            }
            else if (!type.Contains('[')) // Arrays não exigem inicialização!
            {
                throw new CompilerException(startToken, "S012", "Standard variables must be initialized.");
            }

            Consume(TokenType.Semicolon);

            return CreateNode(new VariableDeclarationNode(name, type, initializer, isConstant), startToken);
        }

        /// <summary>Parses an 'unsafe { }' block, a scoped region where raw pointer operations are allowed.</summary>
        private UnsafeBlockNode ParseUnsafeBlock()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_Unsafe);
            var body = ParseBlock();
            return CreateNode(new UnsafeBlockNode(body), startToken);
        }

        /// <summary>Parses a parenthesized formal parameter list: (name: type, name: type, ...).</summary>
        private List<ParameterNode> ParseParameterList()
        {
            Consume(TokenType.OpenParen);

            var parameters = new List<ParameterNode>();
            if (Current.Type != TokenType.CloseParen)
            {
                do
                {
                    string pName = Consume(TokenType.Identifier).Value;
                    Consume(TokenType.Colon);
                    string pType = ConsumeType();
                    parameters.Add(new ParameterNode(pName, pType));
                } while (Match(TokenType.Comma));
            }
            Consume(TokenType.CloseParen);
            return parameters;
        }

        /// <summary>Parses function declarations, including 'unsafe' and external C interop functions.</summary>
        private FunctionDeclarationNode ParseFunction(string moduleOwner)
        {
            var startToken = Current;
            bool isUnsafe = Match(TokenType.Keyword_Unsafe);
            bool isMethod = IsMethodModifier(0);
            if (isMethod) _pos++;
            bool isExtern = Match(TokenType.Keyword_Extern);
            Consume(TokenType.Keyword_Func);

            string name = Consume(TokenType.Identifier).Value;
            var parameters = ParseParameterList();
            Consume(TokenType.Colon);
            string retType = ConsumeType();

            if (isExtern)
            {
                Consume(TokenType.Semicolon);
                return CreateNode(new FunctionDeclarationNode(name, retType, parameters, null!, moduleOwner)
                { IsExtern = true, IsUnsafe = isUnsafe, IsMethod = isMethod }, startToken);
            }

            return CreateNode(new FunctionDeclarationNode(name, retType, parameters, ParseBlock(), moduleOwner)
            { IsUnsafe = isUnsafe, IsMethod = isMethod }, startToken);
        }

        /// <summary>
        /// True when the token at <paramref name="offset"/> is the contextual <c>method</c> modifier,
        /// which is recognized only directly before <c>func</c>.
        /// </summary>
        private bool IsMethodModifier(int offset)
        {
            int index = Math.Min(_pos + offset, _tokens.Count - 1);
            var next = _tokens[Math.Min(index + 1, _tokens.Count - 1)];
            return _tokens[index] is { Type: TokenType.Identifier, Value: "method" } && next.Type == TokenType.Keyword_Func;
        }

        /// <summary>Parses a parenthesized call argument list: (expr, expr, ...).</summary>
        private List<AstNode> ParseCallArguments()
        {
            Consume(TokenType.OpenParen);
            var args = new List<AstNode>();
            if (Current.Type != TokenType.CloseParen)
            {
                do { args.Add(ParseExpression()); } while (Match(TokenType.Comma));
            }
            Consume(TokenType.CloseParen);
            return args;
        }

        /// <summary>Parses a scoped block of code enclosed in braces.</summary>
        private BlockNode ParseBlock()
        {
            var startToken = Current;
            Consume(TokenType.OpenBrace);

            var statements = new List<AstNode>();
            while (Current.Type != TokenType.CloseBrace && Current.Type != TokenType.EndOfFile)
            {
                statements.Add(ParseStatement());
            }

            Consume(TokenType.CloseBrace);
            // Cria o nó já com a lista completa, garantindo imutabilidade se necessário
            return CreateNode(new BlockNode(statements), startToken);
        }

        /// <summary>
        /// Consumes a type token and handles pointer syntax (e.g., "i32", "none*", "u8**").
        /// </summary>
        private string ConsumeType()
        {
            if (Match(TokenType.Ampersand))
            {
                bool mutable = MatchContextualMut();
                return (mutable ? "&mut " : "&") + ConsumeType();
            }
            if (!IsType(Current) && Current.Type != TokenType.Identifier)
                throw new CompilerException(Current, "S003", $"Expected a type but found {Current.Type} ('{Current.Value}')");

            string type = Current.Value;
            _pos++;

            // Pointers
            while (Current.Type == TokenType.Asterisk)
            {
                type += "*";
                _pos++;
            }

            // Arrays
            if (Match(TokenType.OpenBracket))
            {
                var sizeToken = Consume(TokenType.Integer, "Array type must specify a fixed size. Example: i32[4]");
                Consume(TokenType.CloseBracket, "Expected ']' after array size.");
                type += $"[{sizeToken.Value}]";
            }

            return type;
        }

        // --- Expression Hierarchy (Operator Precedence) ---

        private AstNode ParseExpression() => ParseAssignment();

        private AstNode ParseAssignment()
        {
            var expr = ParseConditional();
            if (Match(TokenType.Equals))
            {
                var opToken = Current;
                var value = ParseAssignment();
                if (expr is IdentifierNode || expr is MemberAccessNode || expr is ArrayAccessNode)
                    return CreateNode(new AssignmentNode(expr, value), opToken);

                throw new CompilerException(opToken, "S005", "Invalid assignment target.");
            }
            return expr;
        }

        private AstNode ParseConditional()
        {
            var condition = ParseLogicalOr();
            var question = Current;
            if (!Match(TokenType.QuestionMark)) return condition;

            var whenTrue = ParseExpression();
            Consume(TokenType.Colon, "Expected ':' after the true branch of the conditional expression.");
            var whenFalse = ParseConditional();
            return CreateNode(new ConditionalExpressionNode(condition, whenTrue, whenFalse), question);
        }

        private AstNode ParseLogicalOr()
        {
            var left = ParseLogicalAnd();
            while (Current.Type == TokenType.PipePipe)
            {
                var opToken = Current; _pos++;
                left = CreateNode(new BinaryExpressionNode(left, TokenType.PipePipe, ParseLogicalAnd()), opToken);
            }
            return left;
        }

        private AstNode ParseLogicalAnd()
        {
            var left = ParseEquality();
            while (Current.Type == TokenType.AmpersandAmpersand)
            {
                var opToken = Current; _pos++;
                left = CreateNode(new BinaryExpressionNode(left, TokenType.AmpersandAmpersand, ParseEquality()), opToken);
            }
            return left;
        }

        private AstNode ParseEquality()
        {
            var left = ParseRelational();
            while (Current.Type == TokenType.EqualEqual || Current.Type == TokenType.NotEqual)
            {
                var opToken = Current;
                var op = Current.Type; _pos++;
                left = CreateNode(new BinaryExpressionNode(left, op, ParseRelational()), opToken);
            }
            return left;
        }

        private AstNode ParseRelational()
        {
            var left = ParseAdditive();
            while (Current.Type == TokenType.Less || Current.Type == TokenType.LessEqual ||
                   Current.Type == TokenType.Greater || Current.Type == TokenType.GreaterEqual)
            {
                var opToken = Current;
                var op = Current.Type; _pos++;
                left = CreateNode(new BinaryExpressionNode(left, op, ParseAdditive()), opToken);
            }
            return left;
        }

        private AstNode ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (Current.Type == TokenType.Plus || Current.Type == TokenType.Minus)
            {
                var opToken = Current;
                var op = Current.Type; _pos++;
                left = CreateNode(new BinaryExpressionNode(left, op, ParseMultiplicative()), opToken);
            }
            return left;
        }

        private AstNode ParseMultiplicative()
        {
            var left = ParseUnary();
            while (Current.Type == TokenType.Asterisk || Current.Type == TokenType.Slash || Current.Type == TokenType.Percent)
            {
                var opToken = Current;
                var op = Current.Type; _pos++;
                left = CreateNode(new BinaryExpressionNode(left, op, ParseUnary()), opToken);
            }
            return left;
        }

        private AstNode ParseUnary()
        {
            if (Current.Type == TokenType.Ampersand)
            {
                var token = Consume(TokenType.Ampersand);
                bool mutable = MatchContextualMut();
                return CreateNode(new BorrowExpressionNode(ParseUnary(), mutable), token);
            }
            if (Current.Type == TokenType.Bang || Current.Type == TokenType.Minus)
            {
                var opToken = Current;
                var op = Current.Type; _pos++;
                return CreateNode(new UnaryExpressionNode(op, ParseUnary()), opToken);
            }
            return ParsePostfix();
        }

        private bool MatchContextualMut()
        {
            if (Current.Type != TokenType.Identifier || Current.Value != "mut") return false;
            _pos++;
            return true;
        }

        private AstNode ParsePostfix()
        {
            var left = ParseCastExpression();
            if (Current.Type == TokenType.PlusPlus)
            {
                var opToken = Current; _pos++;
                return CreateNode(new UnaryExpressionNode(TokenType.PlusPlus, left, isPostfix: true), opToken);
            }
            return left;
        }

        private AstNode ParseCastExpression()
        {
            var expr = ParseMemberAccess();

            while (Current.Type == TokenType.Keyword_As)
            {
                var opToken = Current; _pos++;
                expr = CreateNode(new CastExpressionNode(expr, ConsumeType()), opToken);
            }

            return expr;
        }

        /// <summary>
        /// Parses a <c>$"..."</c> literal into literal and <c>{expression[:format]}</c> parts.
        /// Plain string literals never interpolate.
        /// </summary>
        private InterpolatedStringNode ParseInterpolatedString(Token startToken)
        {
            string value = Consume(TokenType.InterpolatedString).Value;
            var interpNode = CreateNode(new InterpolatedStringNode(), startToken);
            int lastClose = 0;

            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] != '{') continue;

                if (i > lastClose)
                    interpNode.Parts.Add(CreateNode(new LiteralNode(value[lastClose..i], "str"), startToken));

                int end = value.IndexOf('}', i);
                if (end == -1) throw new CompilerException(startToken, "S010", "Unclosed interpolation brace '}'.");

                string exprStr = value[(i + 1)..end];
                if (string.IsNullOrWhiteSpace(exprStr))
                    throw new CompilerException(startToken, "S011", "Empty interpolation expression.");

                string? format = null;
                int formatColon = FindInterpolationFormatColon(exprStr);
                if (formatColon != -1)
                {
                    format = exprStr[(formatColon + 1)..];
                    exprStr = exprStr[..formatColon];
                }

                // Offset past '$"' and the preceding text so diagnostics point into the literal.
                var subLexer = new Lexer(exprStr, startToken.Line, startToken.Column + 3 + i);
                var subTokens = subLexer.Tokenize();
                var subParser = new Parser(subTokens, _fileName);

                var parsedExpr = subParser.ParseExpression();
                subParser.Consume(TokenType.EndOfFile, "Unexpected token after the interpolation expression.");
                parsedExpr.FormatSpecifier = format;

                interpNode.Parts.Add(parsedExpr);

                i = end;
                lastClose = end + 1;
            }

            if (lastClose < value.Length)
                interpNode.Parts.Add(CreateNode(new LiteralNode(value[lastClose..], "str"), startToken));

            return interpNode;
        }

        private static int FindInterpolationFormatColon(string expression)
        {
            int pendingConditionals = 0;
            for (int i = 0; i < expression.Length; i++)
            {
                if (expression[i] == '?') pendingConditionals++;
                if (expression[i] != ':') continue;

                if (i + 1 < expression.Length && expression[i + 1] == ':')
                {
                    i++;
                    continue;
                }

                if (pendingConditionals == 0) return i;
                pendingConditionals--;
            }
            return -1;
        }

        /// <summary>Parses primary expressions: literals, identifiers, and parenthesized expressions.</summary>
        private AstNode ParsePrimary()
        {
            var startToken = Current;

            if (Match(TokenType.Keyword_True)) return CreateNode(new LiteralNode(true, "b8"), startToken);
            if (Match(TokenType.Keyword_False)) return CreateNode(new LiteralNode(false, "b8"), startToken);
            if (Current.Type == TokenType.Keyword_New) return ParseNewExpression();
            if (Current.Type == TokenType.Integer) return CreateNode(new LiteralNode(Consume(TokenType.Integer).Value, "i32"), startToken);
            if (Current.Type == TokenType.Float) return CreateNode(new LiteralNode(Consume(TokenType.Float).Value, "f64"), startToken);

            if (Current.Type == TokenType.InterpolatedString) return ParseInterpolatedString(startToken);
            if (Current.Type == TokenType.String)
                return CreateNode(new LiteralNode(Consume(TokenType.String).Value, "str"), startToken);

            if (Current.Type == TokenType.Identifier)
            {
                string name = Consume(TokenType.Identifier).Value;
                while (Match(TokenType.DoubleColon)) name += "::" + Consume(TokenType.Identifier).Value;

                if (Current.Type == TokenType.OpenParen)
                    return CreateNode(new FunctionCallNode(name, ParseCallArguments()), startToken);
                return CreateNode(new IdentifierNode(name), startToken);
            }

            if (Match(TokenType.OpenParen))
            {
                var expr = ParseExpression();
                Consume(TokenType.CloseParen);
                return expr;
            }

            // Struct Initialization: { field = value, field2 = value2 }
            if (Match(TokenType.OpenBrace))
            {
                Token tokenInside = Current;
                Token tokenAfterInside = _pos + 1 < _tokens.Count ? _tokens[_pos + 1] : _tokens[^1];

                if (tokenInside.Type == TokenType.Identifier && tokenAfterInside.Type == TokenType.Equals)
                {
                    var fields = new Dictionary<string, AstNode>();

                    if (Current.Type != TokenType.CloseBrace)
                    {
                        do
                        {
                            var fieldToken = Consume(TokenType.Identifier);
                            string fieldName = fieldToken.Value;
                            Consume(TokenType.Equals, "Expected '=' after field name.");
                            if (!fields.TryAdd(fieldName, ParseExpression()))
                                throw new CompilerException(fieldToken, "S183", $"Field '{fieldName}' is initialized more than once.");

                        } while (Match(TokenType.Comma));
                    }

                    Consume(TokenType.CloseBrace, "Expected '}' to close struct initialization.");
                    return CreateNode(new StructInitializationNode(fields), startToken);
                }
                else
                {
                    var elements = new List<AstNode>();
                    if (Current.Type != TokenType.CloseBrace)
                    {
                        do
                        {
                            elements.Add(ParseExpression());
                        } while (Match(TokenType.Comma));
                    }
                    Consume(TokenType.CloseBrace, "Expected '}' to close array initialization.");
                    return CreateNode(new ArrayInitializationNode(elements), startToken);
                }
            }

            throw new CompilerException(Current, "S004", $"Unexpected token: {Current.Type}");
        }

        /// <summary>
        /// Parses a 'new' expression: new TypeName { field = value, ... }.
        /// Allocates a value on the heap and yields a memory-safe reference.
        /// </summary>
        private NewExpressionNode ParseNewExpression()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_New);

            string typeName = Consume(TokenType.Identifier, "Expected a type name after 'new'.").Value;
            Consume(TokenType.OpenBrace, "Expected '{' to initialize the value created with 'new'.");

            var fields = new Dictionary<string, AstNode>();
            if (Current.Type != TokenType.CloseBrace)
            {
                do
                {
                    var fieldToken = Consume(TokenType.Identifier);
                    string fieldName = fieldToken.Value;
                    Consume(TokenType.Equals, "Expected '=' after field name.");
                    if (!fields.TryAdd(fieldName, ParseExpression()))
                        throw new CompilerException(fieldToken, "S183", $"Field '{fieldName}' is initialized more than once.");
                } while (Match(TokenType.Comma));
            }

            Consume(TokenType.CloseBrace, "Expected '}' to close the 'new' initialization.");
            return CreateNode(new NewExpressionNode(typeName, fields), startToken);
        }

        private StructDeclarationNode ParseStructDeclaration()
        {
            var startToken = Current;
            Consume(TokenType.Keyword_Struct);
            string name = Consume(TokenType.Identifier).Value;
            Consume(TokenType.OpenBrace);

            var fields = new List<VariableDeclarationNode>();
            while (Current.Type != TokenType.CloseBrace && Current.Type != TokenType.EndOfFile)
            {
                var fieldToken = Consume(TokenType.Identifier);
                string fieldName = fieldToken.Value;
                Consume(TokenType.Colon);
                string fieldType = ConsumeType();
                Consume(TokenType.Semicolon);

                fields.Add(CreateNode(new VariableDeclarationNode(fieldName, fieldType, null!, false), fieldToken));
            }
            Consume(TokenType.CloseBrace);

            return CreateNode(new StructDeclarationNode(name, fields), startToken);
        }

        private AstNode ParseMemberAccess()
        {
            var left = ParsePrimary();
            while (true)
            {
                if (Match(TokenType.Dot))
                {
                    var opToken = Current;
                    string propertyName = Consume(TokenType.Identifier, "Expected property name.").Value;
                    // 'value.name(...)' is always an extension-method call; 'value.name' is always a field.
                    left = Current.Type == TokenType.OpenParen
                        ? CreateNode(new MethodCallNode(left, propertyName, ParseCallArguments()), opToken)
                        : CreateNode(new MemberAccessNode(left, propertyName), opToken);
                }
                else if (Match(TokenType.OpenBracket))
                {
                    var opToken = Current;
                    var index = ParseExpression();
                    Consume(TokenType.CloseBracket, "Expected ']' after array index.");
                    left = CreateNode(new ArrayAccessNode(left, index), opToken);
                }
                else break;
            }
            return left;
        }
    }
}
