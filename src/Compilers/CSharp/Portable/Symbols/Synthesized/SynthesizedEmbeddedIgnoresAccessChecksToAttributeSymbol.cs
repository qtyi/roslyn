// Copyright (c) Microsoft.  All Rights Reserved.  Licensed under the Apache License, Version 2.0.  See License.txt in the project root for license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Microsoft.CodeAnalysis.CSharp.Symbols
{
    /// <summary>
    /// Represents the compiler generated and embedded
    /// <c>System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute</c> type used when the
    /// target framework does not provide it. It has a single public read-only field and a
    /// constructor that stores the assembly name passed to the attribute.
    /// </summary>
    internal sealed class SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol : SynthesizedEmbeddedAttributeSymbol
    {
        private readonly ImmutableArray<FieldSymbol> _fields;

        public SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol(
            CSharpCompilation compilation,
            DiagnosticBag diagnostics)
            : this(compilation, diagnostics, new ConstructorData())
        {
        }

        private SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol(
            CSharpCompilation compilation,
            DiagnosticBag diagnostics,
            ConstructorData data)
            : base(AttributeDescription.IgnoresAccessChecksToAttribute, compilation, data.GetConstructors, diagnostics)
        {
            _fields = ImmutableArray.Create<FieldSymbol>(data.Field);
        }

        internal override IEnumerable<FieldSymbol> GetFieldsToEmit() => _fields;

        internal override AttributeUsageInfo GetAttributeUsageInfo()
        {
            return new AttributeUsageInfo(AttributeTargets.Assembly, allowMultiple: true, inherited: false);
        }

        private sealed class ConstructorData
        {
            internal SynthesizedFieldSymbol Field;

            internal ImmutableArray<MethodSymbol> GetConstructors(
                CSharpCompilation compilation,
                NamedTypeSymbol containingType,
                DiagnosticBag diagnostics)
            {
                var stringType = compilation.GetSpecialType(SpecialType.System_String);
                Binder.ReportUseSiteDiagnostics(stringType, diagnostics, Location.None);

                Field = new SynthesizedFieldSymbol(
                    containingType,
                    stringType,
                    "AssemblyName",
                    isPublic: true,
                    isReadOnly: true,
                    isStatic: false);

                var constructors = ImmutableArray.Create<MethodSymbol>(
                    new SynthesizedEmbeddedAttributeConstructorWithBodySymbol(
                        containingType,
                        m => ImmutableArray.Create(SynthesizedParameterSymbol.Create(m, TypeSymbolWithAnnotations.Create(stringType), 0, RefKind.None)),
                        GenerateConstructorBody));

                // Ensure we never get out of sync with the description
                Debug.Assert(constructors.Length == AttributeDescription.IgnoresAccessChecksToAttribute.Signatures.Length);
                return constructors;
            }

            private void GenerateConstructorBody(SyntheticBoundNodeFactory factory, ArrayBuilder<BoundStatement> statements, ImmutableArray<ParameterSymbol> parameters)
            {
                statements.Add(
                    factory.ExpressionStatement(
                        factory.AssignmentExpression(
                            factory.Field(factory.This(), Field),
                            factory.Parameter(parameters.Single()))));
            }
        }
    }

    internal sealed class SynthesizedEmbeddedAttributeConstructorWithBodySymbol : SynthesizedInstanceConstructor
    {
        private readonly ImmutableArray<ParameterSymbol> _parameters;
        private readonly Action<SyntheticBoundNodeFactory, ArrayBuilder<BoundStatement>, ImmutableArray<ParameterSymbol>> _getConstructorBody;

        internal SynthesizedEmbeddedAttributeConstructorWithBodySymbol(
            NamedTypeSymbol containingType,
            Func<MethodSymbol, ImmutableArray<ParameterSymbol>> getParameters,
            Action<SyntheticBoundNodeFactory, ArrayBuilder<BoundStatement>, ImmutableArray<ParameterSymbol>> getConstructorBody) :
            base(containingType)
        {
            _parameters = getParameters(this);
            _getConstructorBody = getConstructorBody;
        }

        public override ImmutableArray<ParameterSymbol> Parameters => _parameters;

        internal override void GenerateMethodBody(TypeCompilationState compilationState, DiagnosticBag diagnostics)
        {
            GenerateMethodBodyCore(compilationState, diagnostics);
        }

        protected override void GenerateMethodBodyStatements(SyntheticBoundNodeFactory factory, ArrayBuilder<BoundStatement> statements, DiagnosticBag diagnostics) => _getConstructorBody(factory, statements, _parameters);
    }
}
