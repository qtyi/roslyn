// Copyright (c) Microsoft.  All Rights Reserved.  Licensed under the Apache License, Version 2.0.  See License.txt in the project root for license information.

using Microsoft.Cci;
using Roslyn.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Emit;
using System.Diagnostics;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Microsoft.CodeAnalysis.CSharp.Symbols
{
    /// <summary>
    /// Represents the compiler generated and embedded
    /// <c>System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute</c> type used when the
    /// target framework does not provide it. It has a single public read-only field and a
    /// constructor that stores the assembly name passed to the attribute.
    /// </summary>
    internal sealed class SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol : NamedTypeSymbol
    {
        private readonly string _name;
        private readonly NamedTypeSymbol _baseType;
        private readonly NamespaceSymbol _namespace;
        private readonly ImmutableArray<FieldSymbol> _fields;
        private readonly ImmutableArray<Symbol> _members;
        private readonly ModuleSymbol _module;

        public SynthesizedEmbeddedIgnoresAccessChecksToAttributeSymbol(CSharpCompilation compilation, DiagnosticBag diagnostics)
        {
            var description = AttributeDescription.IgnoresAccessChecksToAttribute;

            _name = description.Name;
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
            _members = ImmutableArray.Create<Symbol>(Constructor);

            Debug.Assert(AttributeDescription.IgnoresAccessChecksToAttribute.Signatures.Length == 1);

            _module = compilation.SourceModule;

            _namespace = compilation.SourceModule.GlobalNamespace;
            foreach (var part in description.Namespace.Split('.'))
            {
                _namespace = new MissingNamespaceSymbol(_namespace, part);
            }
        }

        public SynthesizedEmbeddedIgnoresAccessChecksToAttributeConstructorSymbol Constructor { get; private set; }

        public override int Arity => 0;

        public override ImmutableArray<TypeParameterSymbol> TypeParameters => ImmutableArray<TypeParameterSymbol>.Empty;

        public override NamedTypeSymbol ConstructedFrom => this;

        public override bool MightContainExtensionMethods => false;

        public override string Name => _name;

        public override IEnumerable<string> MemberNames => SpecializedCollections.SingletonEnumerable(Constructor.Name);

        public override Accessibility DeclaredAccessibility => Accessibility.Internal;

        public override TypeKind TypeKind => TypeKind.Class;

        public override Symbol ContainingSymbol => _namespace;

        internal override ModuleSymbol ContainingModule => _module;

        public override AssemblySymbol ContainingAssembly => _module.ContainingAssembly;

        public override NamespaceSymbol ContainingNamespace => _namespace;

        public override ImmutableArray<Location> Locations => ImmutableArray<Location>.Empty;

        public override ImmutableArray<SyntaxReference> DeclaringSyntaxReferences => ImmutableArray<SyntaxReference>.Empty;

        public override bool IsStatic => false;

        internal override bool IsByRefLikeType => false;

        internal override bool IsReadOnly => false;

        public override bool IsAbstract => false;

        public override bool IsSealed => true;

        internal override bool HasTypeArgumentsCustomModifiers => false;

        internal override ImmutableArray<TypeSymbol> TypeArgumentsNoUseSiteDiagnostics => ImmutableArray<TypeSymbol>.Empty;

        internal override bool MangleName => false;

        internal override bool HasCodeAnalysisEmbeddedAttribute => true;

        internal override bool HasSpecialName => false;

        internal override bool IsComImport => false;

        internal override bool IsWindowsRuntimeImport => false;

        internal override bool ShouldAddWinRTMembers => false;

        public override bool IsSerializable => false;

        internal override TypeLayout Layout => default(TypeLayout);

        internal override CharSet MarshallingCharSet => DefaultMarshallingCharSet;

        internal override bool HasDeclarativeSecurity => false;

        internal override bool IsInterface => false;

        internal override NamedTypeSymbol BaseTypeNoUseSiteDiagnostics => _baseType;

        internal override ObsoleteAttributeData ObsoleteAttributeData => null;

        public override ImmutableArray<Symbol> GetMembers() => _members;

        public override ImmutableArray<Symbol> GetMembers(string name) => Constructor.Name == name ? _members : ImmutableArray<Symbol>.Empty;

        public override ImmutableArray<CustomModifier> GetTypeArgumentCustomModifiers(int ordinal) => ImmutableArray<CustomModifier>.Empty;

        public override ImmutableArray<NamedTypeSymbol> GetTypeMembers() => ImmutableArray<NamedTypeSymbol>.Empty;

        public override ImmutableArray<NamedTypeSymbol> GetTypeMembers(string name) => ImmutableArray<NamedTypeSymbol>.Empty;

        public override ImmutableArray<NamedTypeSymbol> GetTypeMembers(string name, int arity) => ImmutableArray<NamedTypeSymbol>.Empty;

        internal override ImmutableArray<string> GetAppliedConditionalSymbols() => ImmutableArray<string>.Empty;

        internal override AttributeUsageInfo GetAttributeUsageInfo()
        {
            return new AttributeUsageInfo(AttributeTargets.Assembly, allowMultiple: true, inherited: false);
        }

        internal override NamedTypeSymbol GetDeclaredBaseType(ConsList<Symbol> basesBeingResolved) => _baseType;

        internal override ImmutableArray<NamedTypeSymbol> GetDeclaredInterfaces(ConsList<Symbol> basesBeingResolved) => ImmutableArray<NamedTypeSymbol>.Empty;

        internal override ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers() => GetMembers();

        internal override ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers(string name) => GetMembers(name);

        internal override IEnumerable<FieldSymbol> GetFieldsToEmit() => _fields;

        internal override ImmutableArray<NamedTypeSymbol> GetInterfacesToEmit() => ImmutableArray<NamedTypeSymbol>.Empty;

        internal override IEnumerable<SecurityAttribute> GetSecurityInformation() => null;

        internal override ImmutableArray<NamedTypeSymbol> InterfacesNoUseSiteDiagnostics(ConsList<Symbol> basesBeingResolved = null) => ImmutableArray<NamedTypeSymbol>.Empty;

        internal override void AddSynthesizedAttributes(PEModuleBuilder moduleBuilder, ref ArrayBuilder<SynthesizedAttributeData> attributes)
        {
            base.AddSynthesizedAttributes(moduleBuilder, ref attributes);

            AddSynthesizedAttribute(
                ref attributes,
                moduleBuilder.Compilation.TrySynthesizeAttribute(WellKnownMember.System_Runtime_CompilerServices_CompilerGeneratedAttribute__ctor));

            AddSynthesizedAttribute(
                ref attributes,
                moduleBuilder.SynthesizeEmbeddedAttribute());

            var usageInfo = GetAttributeUsageInfo();
            if (usageInfo != AttributeUsageInfo.Default)
            {
                AddSynthesizedAttribute(
                    ref attributes,
                    moduleBuilder.Compilation.SynthesizeAttributeUsageAttribute(usageInfo.ValidTargets, usageInfo.AllowMultiple, usageInfo.Inherited));
            }
        }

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
                factory.CurrentFunction = this;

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
