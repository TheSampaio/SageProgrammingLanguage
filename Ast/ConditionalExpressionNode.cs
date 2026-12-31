using Sage.Interfaces;

namespace Sage.Ast
{
    /// <summary>A conditional expression that evaluates exactly one of its result branches.</summary>
    public sealed class ConditionalExpressionNode(AstNode condition, AstNode whenTrue, AstNode whenFalse) : AstNode
    {
        public AstNode Condition { get; } = condition;
        public AstNode WhenTrue { get; } = whenTrue;
        public AstNode WhenFalse { get; } = whenFalse;
        public string? ResultType { get; set; }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.Visit(this);
    }
}
