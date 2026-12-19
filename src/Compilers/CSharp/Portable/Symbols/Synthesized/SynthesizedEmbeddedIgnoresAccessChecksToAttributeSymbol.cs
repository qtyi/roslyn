// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable disable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Microsoft.CodeAnalysis.CSharp.Symbols
{
    internal sealed class SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol : SynthesizedEmbeddedAttributeSymbolBase
    {
        private readonly SynthesizedFieldSymbol _field;
        private readonly ImmutableArray<MethodSymbol> _constructors;

        public SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol(
            CSharpCompilation compilation,
            DiagnosticBag diagnostics)
            : base(AttributeDescription.IgnoresAccessChecksToAttribute, compilation, diagnostics)
        {
            var stringType = compilation.GetSpecialType(SpecialType.System_String);
            Binder.ReportUseSiteDiagnostics(stringType, diagnostics, Location.None);

            _field = new SynthesizedFieldSymbol(
                    this,
                    stringType,
                    "AssemblyName",
                    isPublic: true,
                    isReadOnly: true,
                    isStatic: false);

            _constructors = ImmutableArray.Create<MethodSymbol>(
                new SynthesizedEmbeddedAttributeConstructorWithBodySymbol(
                    this,
                    m => ImmutableArray.Create(SynthesizedParameterSymbol.Create(m, TypeWithAnnotations.Create(stringType), 0, RefKind.None)),
                    GenerateConstructorBody));

            // Ensure we never get out of sync with the description
            Debug.Assert(_constructors.Length == AttributeDescription.IgnoresAccessChecksToAttribute.Signatures.Length);
        }

        internal override IEnumerable<FieldSymbol> GetFieldsToEmit() => ImmutableArray.Create<FieldSymbol>(_field);

        public override ImmutableArray<MethodSymbol> Constructors => _constructors;

        internal override AttributeUsageInfo GetAttributeUsageInfo()
        {
            return new AttributeUsageInfo(AttributeTargets.Assembly, allowMultiple: true, inherited: false);
        }

        private void GenerateConstructorBody(SyntheticBoundNodeFactory factory, ArrayBuilder<BoundStatement> statements, ImmutableArray<ParameterSymbol> parameters)
        {
            statements.Add(
                factory.ExpressionStatement(
                    factory.AssignmentExpression(
                        factory.Field(factory.This(), _field),
                        factory.Parameter(parameters.Single())
                    )
                )
            );
        }
    }
}
