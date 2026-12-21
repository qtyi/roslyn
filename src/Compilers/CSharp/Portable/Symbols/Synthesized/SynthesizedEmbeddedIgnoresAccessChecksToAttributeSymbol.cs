// Copyright (c) Microsoft.  All Rights Reserved.  Licensed under the Apache License, Version 2.0.  See License.txt in the project root for license information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis.CSharp.Emit;
using Roslyn.Utilities;

namespace Microsoft.CodeAnalysis.CSharp.Symbols
{
    /// <summary>
    /// Represents the compiler generated and embedded
    /// <c>System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute</c> type used when the
    /// target framework does not provide it. It has a single public read-only field and a
    /// constructor that stores the assembly name passed to the attribute.
    /// </summary>
    internal sealed class SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol : SynthesizedContainer
    {
        private readonly NamedTypeSymbol _baseType;
        private readonly NamespaceSymbol _namespace;
        private readonly ImmutableArray<FieldSymbol> _fields;
        private readonly ImmutableArray<Symbol> _members;

        public SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol(CSharpCompilation compilation, DiagnosticBag diagnostics)
            : base(AttributeDescription.IgnoresAccessChecksToAttribute.Name, ImmutableArray<TypeParameterSymbol>.Empty, TypeMap.Empty)
        {
            var description = AttributeDescription.IgnoresAccessChecksToAttribute;

            _baseType = compilation.GetWellKnownType(WellKnownType.System_Attribute);

            // Report errors in case base type was missing or bad
            Binder.ReportUseSiteDiagnostics(_baseType, diagnostics, Location.None);

            var stringType = compilation.GetSpecialType(SpecialType.System_String);
            Binder.ReportUseSiteDiagnostics(stringType, diagnostics, Location.None);

            var field = new SynthesizedFieldSymbol(
                this,
                stringType,
                "AssemblyName",
                isPublic: true,
                isReadOnly: true,
                isStatic: false);

            Constructor = new SynthesizedEmbeddedIgnoresAccessChecksToAttributeConstructorSymbol(this, field, stringType);
            _fields = ImmutableArray.Create<FieldSymbol>(field);
            _members = ImmutableArray.Create<Symbol>(Constructor, field);

            Debug.Assert(AttributeDescription.IgnoresAccessChecksToAttribute.Signatures.Length == 1);

            _namespace = compilation.SourceModule.GlobalNamespace;
            foreach (var part in description.Namespace.Split('.'))
            {
                _namespace = new MissingNamespaceSymbol(_namespace, part);
            }
        }

        internal override MethodSymbol Constructor { get; }

        internal override bool MangleName => false;

        public override int Arity => 0;

        public override NamedTypeSymbol ConstructedFrom => this;

        public override bool MightContainExtensionMethods => false;

        public override IEnumerable<string> MemberNames => SpecializedCollections.SingletonEnumerable(Constructor.Name);

        public override Accessibility DeclaredAccessibility => Accessibility.Internal;

        public override TypeKind TypeKind => TypeKind.Class;

        public override Symbol ContainingSymbol => _namespace;

        internal override ModuleSymbol ContainingModule => _namespace.ContainingModule;

        public override AssemblySymbol ContainingAssembly => _namespace.ContainingAssembly;

        public override NamespaceSymbol ContainingNamespace => _namespace;

        public override ImmutableArray<Location> Locations => ImmutableArray<Location>.Empty;

        public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences => ImmutableArray<SyntaxReference>.Empty;

        public override bool IsStatic => false;

        public override bool IsAbstract => false;

        public override bool IsSealed => true;

        internal override bool HasSpecialName => false;

        internal override bool IsComImport => false;

        internal override bool IsWindowsRuntimeImport => false;

        internal override bool ShouldAddWinRTMembers => false;

        internal override bool IsSerializable => false;

        internal override TypeLayout Layout => default(TypeLayout);

        internal override CharSet MarshallingCharSet => DefaultMarshallingCharSet;

        internal override bool HasDeclarativeSecurity => false;

        internal override NamedTypeSymbol BaseTypeNoUseSiteDiagnostics => _baseType;

        public override ImmutableArray<Symbol> GetMembers() => _members;

        public override ImmutableArray<Symbol> GetMembers(string name) => Constructor.Name == name ? _members : ImmutableArray<Symbol>.Empty;

        public override ImmutableArray<NamedTypeSymbol> GetTypeMembers() => ImmutableArray<NamedTypeSymbol>.Empty;

        public override ImmutableArray<NamedTypeSymbol> GetTypeMembers(string name) => ImmutableArray<NamedTypeSymbol>.Empty;

        public override ImmutableArray<NamedTypeSymbol> GetTypeMembers(string name, int arity) => ImmutableArray<NamedTypeSymbol>.Empty;

        internal override IEnumerable<Microsoft.Cci.SecurityAttribute> GetSecurityInformation() => null;

        internal override AttributeUsageInfo GetAttributeUsageInfo()
        {
            return new AttributeUsageInfo(AttributeTargets.Assembly, allowMultiple: true, inherited: false);
        }

        internal override void AddSynthesizedAttributes(ModuleCompilationState compilationState, ref ArrayBuilder<SynthesizedAttributeData> attributes)
        {
            base.AddSynthesizedAttributes(compilationState, ref attributes);

            var usageInfo = GetAttributeUsageInfo();
            if (usageInfo != AttributeUsageInfo.Default)
            {
                AddSynthesizedAttribute(
                    ref attributes,
                    ContainingSymbol.DeclaringCompilation.SynthesizeAttributeUsageAttribute(usageInfo.ValidTargets, usageInfo.AllowMultiple, usageInfo.Inherited));
            }
        }

        internal override IEnumerable<FieldSymbol> GetFieldsToEmit() => _fields;

        public override ImmutableArray<CustomModifier> GetTypeArgumentCustomModifiers(int ordinal) => ImmutableArray<CustomModifier>.Empty;

        internal sealed class SynthesizedEmbeddedIgnoresAccessChecksToAttributeConstructorSymbol : SynthesizedInstanceConstructor
        {
            private readonly FieldSymbol _field;
            private readonly ImmutableArray<ParameterSymbol> _parameters;

            public SynthesizedEmbeddedIgnoresAccessChecksToAttributeConstructorSymbol(
                SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol containingType,
                FieldSymbol field,
                TypeSymbol stringType)
                : base(containingType)
            {
                _field = field;
                _parameters = ImmutableArray.Create(SynthesizedParameterSymbol.Create(this, stringType, 0, RefKind.None));
            }

            public override ImmutableArray<ParameterSymbol> Parameters => _parameters;

            internal override void GenerateMethodBody(TypeCompilationState compilationState, DiagnosticBag diagnostics)
            {
                if (ContainingType.BaseTypeNoUseSiteDiagnostics is MissingMetadataTypeSymbol)
                {
                    // System_Attribute is missing. Don't generate anything.
                    return;
                }

                var factory = new SyntheticBoundNodeFactory(this, this.GetNonNullSyntaxNode(), compilationState, diagnostics);
                factory.CurrentMethod = this;

                var baseConstructorCall = MethodCompiler.GenerateBaseParameterlessConstructorInitializer(this, diagnostics);
                if (baseConstructorCall == null)
                {
                    // This may happen if Attribute..ctor is not found or is inaccessible.
                    return;
                }

                var statements = ArrayBuilder<BoundStatement>.GetInstance();
                statements.Add(factory.ExpressionStatement(baseConstructorCall));
                statements.Add(
                    factory.ExpressionStatement(
                        factory.AssignmentExpression(
                            factory.Field(factory.This(), _field),
                            factory.Parameter(_parameters[0]))));
                statements.Add(factory.Return());

                var block = factory.Block(statements.ToImmutableAndFree());

                factory.CloseMethod(block);
            }
        }
    }
}
