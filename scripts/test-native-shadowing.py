"""Names that hide other names in the native client. Unreal builds treat C4456 to C4459 as errors,
and nothing but Unreal compiles that code, so this reads it for them. Needs tree-sitter-cpp."""
import os
from pathlib import Path
import unittest

try:
    from tree_sitter import Language, Parser
    import tree_sitter_cpp
except ImportError:
    Parser = None

SOURCE = Path(os.environ.get("MASKYR_NATIVE_SOURCE") or Path(__file__).resolve().parents[1] / "src/unreal/Source")
# Members that project classes inherit from the engine and that are easy to take by accident.
ENGINE = {"A": {"Owner", "Instigator", "Role", "Tags", "Children", "InputComponent", "RootComponent", "Layers"},
          "U": {"Outer", "Skeleton"}}
NAMED = ("identifier", "field_identifier")


def text(node):
    return node.text.decode("utf-8")


def names(declarator):
    """The names a declarator introduces."""
    if declarator is None:
        return []
    if declarator.type in NAMED:
        return [declarator]
    if declarator.type == "structured_binding_declarator":
        return [c for c in declarator.named_children if c.type in NAMED]
    inner = declarator.child_by_field_name("declarator")
    if inner is None and declarator.type in ("reference_declarator", "parenthesized_declarator"):
        inner = next(iter(declarator.named_children), None)
    return names(inner)


def static(node):
    return any(c.type == "storage_class_specifier" and text(c) == "static" for c in node.children)


def declared(node):
    """The function declarator of a declaration or definition, if it has one."""
    while node is not None and node.type != "function_declarator":
        node = node.child_by_field_name("declarator") or next(
            (c for c in node.named_children if c.type.endswith("declarator")), None)
    return node


def walk(node):
    yield node
    for child in node.children:
        yield from walk(child)


class Classes:
    def __init__(self, trees):
        # A static function has no object, so its names hide no member.
        self.members, self.bases, self.statics = {}, {}, set()
        for tree in trees:
            for node in walk(tree.root_node):
                if node.type not in ("class_specifier", "struct_specifier"):
                    continue
                name, body = node.child_by_field_name("name"), node.child_by_field_name("body")
                if name is None or body is None:
                    continue
                fields = self.members.setdefault(text(name), set())
                for field in body.named_children:
                    for item in [field] if field.type != "template_declaration" else field.named_children:
                        if item.type in ("field_declaration", "function_definition") and static(item):
                            function = declared(item)
                            if function is not None:
                                self.statics.add((text(name), text(function.child_by_field_name("declarator"))))
                        if item.type != "field_declaration":
                            continue
                        for declarator in item.children_by_field_name("declarator"):
                            if declarator.type != "function_declarator":
                                fields.update(text(n) for n in names(declarator))
                for child in node.named_children:
                    if child.type == "base_class_clause":
                        self.bases[text(name)] = [text(b) for b in child.named_children if b.type == "type_identifier"]

    def hidden(self, owner):
        found = set(self.members.get(owner, ()))
        for base in self.bases.get(owner, ()):
            found |= self.hidden(base)
        if owner and len(owner) > 1 and owner[1].isupper() and (owner in self.bases or owner in self.members):
            found |= ENGINE.get(owner[0], set())
        return found


class Reader:
    def __init__(self, path, classes, globals_):
        self.path, self.classes, self.globals, self.found = path, classes, globals_, []

    def declare(self, node, scopes, members):
        name = text(node)
        where = "%s:%d '%s'" % (self.path.name, node.start_point[0] + 1, name)
        if any(name in scope for scope in scopes):
            self.found.append(where + " hides a local or parameter declared above")
        elif name in members:
            self.found.append(where + " hides a class member")
        elif name in self.globals:
            self.found.append(where + " hides a global")
        scopes[-1].add(name)

    def read(self, node, scopes, members):
        kind = node.type
        if kind in ("class_specifier", "struct_specifier"):
            name, body = node.child_by_field_name("name"), node.child_by_field_name("body")
            if body is not None:
                owned = self.classes.hidden(text(name)) if name is not None else set()
                for child in body.named_children:
                    self.read(child, [], owned)
            return
        if kind == "function_definition":
            inner = declared(node)
            if inner is None:
                return
            named = inner.child_by_field_name("declarator")
            if named is not None and named.type == "qualified_identifier":
                scope, method = named.child_by_field_name("scope"), named.child_by_field_name("name")
                owner = text(scope) if scope is not None else ""
                members = set() if (owner, text(method)) in self.classes.statics else self.classes.hidden(owner)
            elif static(node):
                members = set()
            scopes = [*scopes, set()]
            for parameter in inner.child_by_field_name("parameters").named_children:
                for n in names(parameter.child_by_field_name("declarator")):
                    self.declare(n, scopes, members)
            body = node.child_by_field_name("body")
            for child in node.named_children:
                if child.type == "field_initializer_list":
                    self.read(child, scopes, members)
            if body is not None:
                for child in body.named_children:
                    self.read(child, scopes, members)
            return
        if kind == "lambda_expression":
            scopes = [*scopes, set()]
            head = node.child_by_field_name("declarator")
            parameters = head.child_by_field_name("parameters") if head is not None else None
            for parameter in parameters.named_children if parameters is not None else []:
                for n in names(parameter.child_by_field_name("declarator")):
                    self.declare(n, scopes, members)
            for child in node.child_by_field_name("body").named_children:
                self.read(child, scopes, members)
            return
        if kind in ("compound_statement", "for_statement", "for_range_loop", "if_statement", "while_statement",
                    "switch_statement"):
            scopes = [*scopes, set()]
        if kind == "declaration" and scopes:
            for declarator in node.children_by_field_name("declarator"):
                for n in names(declarator):
                    self.declare(n, scopes, members)
                value = declarator.child_by_field_name("value")
                if value is not None:
                    self.read(value, scopes, members)
            return
        if kind == "for_range_loop":
            for n in names(node.child_by_field_name("declarator")):
                self.declare(n, scopes, members)
        for child in node.named_children:
            self.read(child, scopes, members)


def globals_of(tree):
    found, pending = set(), [tree.root_node]
    while pending:
        node = pending.pop()
        for child in node.named_children:
            if child.type in ("namespace_definition", "declaration_list", "preproc_ifdef", "preproc_if"):
                pending.append(child)
            elif child.type == "declaration":
                for declarator in child.children_by_field_name("declarator"):
                    if declarator.type != "function_declarator":
                        found.update(text(n) for n in names(declarator))
    return found


def hidden_names(sources):
    parser = Parser(Language(tree_sitter_cpp.language()))
    # Export macros between `class` and its name would be read as the name.
    trees = {path: parser.parse(code.replace("MASKYR_API ", "").encode("utf-8")) for path, code in sources.items()}
    classes = Classes(trees.values())
    found = []
    for path, tree in trees.items():
        reader = Reader(path, classes, globals_of(tree))
        reader.read(tree.root_node, [], set())
        found += reader.found
    return found


@unittest.skipIf(Parser is None, "tree-sitter-cpp is not installed")
class NativeShadowingTests(unittest.TestCase):
    def test_the_reader_sees_each_way_a_name_is_hidden(self):
        sample = """
        namespace { int Shared=0; }
        class AView { int Member=0; void Go(int Given); };
        void AView::Go(int Given)
        {
            const auto* Locked=Find();
            for(const auto& V:Doors){const bool Locked=V.Night;}
            int Member=1;
            if(Given){float Given=0;}
            auto Again=[&](int Locked){return Locked;};
            int Shared=2;
            if(auto* Hit=Find()){}else if(auto* Hit=Find()){}
        }
        """
        found = hidden_names({Path("Sample.cpp"): sample})
        self.assertEqual(sorted(line.split("'")[1] for line in found),
                         sorted(["Locked", "Member", "Given", "Locked", "Shared", "Hit"]), found)

    def test_siblings_and_other_classes_are_left_alone(self):
        sample = """
        struct FOther { int Count=0; };
        class AView { int Held=0; void Go(); static int Pure(int Held); };
        int AView::Pure(int Held){return Held;}
        void AView::Go()
        {
            for(int I=0;I<2;++I){const int Count=I;}
            for(int I=0;I<2;++I){const int Count=I;}
            if(const auto* L=Find();L){}
            if(const auto* L=Find();L){}
        }
        """
        self.assertEqual(hidden_names({Path("Sample.cpp"): sample}), [])

    def test_no_name_in_the_client_hides_another(self):
        sources = {path: path.read_text(encoding="utf-8-sig") for path in sorted(SOURCE.rglob("*"))
                   if path.suffix in (".cpp", ".h")}
        self.assertGreater(len(sources), 40)
        found = hidden_names(sources)
        self.assertEqual(found, [], "\n" + "\n".join(found))


if __name__ == "__main__":
    unittest.main()
