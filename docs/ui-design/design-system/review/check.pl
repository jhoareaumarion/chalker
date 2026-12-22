#!/usr/bin/perl
# Reviewing aid, NOT part of the product.
#
# Static checks of the design system, its specimens and the mockups.
# It replaces nothing a browser shows: it cannot see a layout.
#
# Run from anywhere:   perl docs/ui-design/design-system/review/check.pl
# Exit code 0 when every check passes. Needs only core Perl.
use strict; use warnings; use utf8;
use File::Basename qw(dirname basename);
use File::Spec;
use Cwd qw(abs_path);
binmode(STDOUT, ":utf8");

my $DS   = abs_path(File::Spec->catdir(dirname(abs_path($0)), ".."));
my $MOCK = abs_path(File::Spec->catdir($DS, "..", "mockups"));
my $fail = 0;
sub ok   { print "  ok    $_[0]\n" }
sub bad  { print "  FAIL  $_[0]\n"; $fail++ }
sub slurp { open my $f, "<:utf8", $_[0] or die "$_[0]: $!"; local $/; my $s = <$f>; close $f; $s }
sub nocomment { my $s = shift; $s =~ s{/\*.*?\*/}{}gs; $s }
sub classes_defined { my $css = nocomment(shift); $css =~ s/url\([^)]*\)//g; $css =~ s/"[^"]*"//g; my %c; $c{$1} = 1 while $css =~ /\.(-?[a-zA-Z_][\w-]*)/g; \%c }

my %css = map { $_ => slurp("$DS/$_") } qw(css/tokens.css css/chalker.css review/theme-preview.css specimens/specimen.css);
$css{"mockup.css"} = slurp("$MOCK/assets/mockup.css");
my $product = classes_defined($css{"css/tokens.css"} . $css{"css/chalker.css"});
my $aid = classes_defined($css{"review/theme-preview.css"} . $css{"specimens/specimen.css"} . $css{"mockup.css"});
my @mock = sort glob("$MOCK/*.html");
my @spec = sort (glob("$DS/specimens/*.html"), glob("$DS/specimens/frames/*.html"));
my %html = map { $_ => slurp($_) } (@mock, @spec);
printf "Files: %d mockup pages, %d specimen pages, %d product classes, %d reviewing-aid classes\n\n",
  scalar @mock, scalar @spec, scalar keys %$product, scalar keys %$aid;

# 1. Classes -----------------------------------------------------------------
print "1. Classes\n";
# Classes that only name an element, for a script or a test: they have no style.
my %hook = map { $_ => 1 } qw(chip-count line-row mt-name picker-name quantity-row session-fold-muscles);
my (%used, %undefined);
for my $f (sort keys %html) {
  while ($html{$f} =~ /\bclass="([^"]*)"/g) {
    for my $c (split ' ', $1) { $used{$c}++; $undefined{$c}{basename($f)} = 1 unless $product->{$c} || $aid->{$c} || $hook{$c}; }
  }
}
if (%undefined) { bad("class used but defined nowhere: $_ (" . join(", ", sort keys %{$undefined{$_}}) . ")") for sort keys %undefined }
else { ok("every class used in the mockups and specimens is defined (" . scalar(keys %used) . " distinct classes used)") }
my %library = map { $_ => 1 } qw(htmx-request is-hinting is-shown more-after more-before no-pre);   # set by htmx or a script, never written in a page
my @unused = grep { !$used{$_} && !$library{$_} } sort keys %$product;
@unused ? bad("product class never used in a mockup or specimen: @unused") : ok("every product class is used at least once (classes set by a script allowed)");
my @unused_aid = grep { !$used{$_} } sort keys %$aid;
@unused_aid ? bad("reviewing-aid class never used: @unused_aid") : ok("every reviewing-aid class is used");
my @specless = grep { my $c = $_; !grep { $html{$_} =~ /\bclass="(?:[^"]* )?\Q$c\E(?: [^"]*)?"/ } @spec } grep { !$library{$_} } sort keys %$product;
@specless ? bad("product class with no specimen: @specless") : ok("every product class appears in at least one specimen page");
my @old = qw(back back-link where who chalk dust load when what note sep state-achieved state-available state-locked row-locked
  part-invalid pr-cell-none record-current node-achieved node-available node-locked edge-pending arrow-pending lift-name
  session-title part-no session-date bar flag file issues btn-quiet family-grid fam shrink tape);
my @left = grep { $used{$_} || $product->{$_} } @old;
@left ? bad("old class name still present: @left") : ok("none of the " . scalar(@old) . " retired class names is left in pages or product CSS");

# 2. Pages: links, assets, ids, rules of the architecture -----------------------
print "\n2. Pages\n";
my ($nlinks, $nfrag, @p) = (0, 0);
for my $f (sort keys %html) {
  my $h = $html{$f}; my $b = basename($f); my $dir = dirname($f);
  my %ids; my @dup;
  while ($h =~ /\bid="([^"]*)"/g) { push @dup, $1 if $ids{$1}++ }
  push @p, "$b: duplicate id @dup" if @dup;
  while ($h =~ /\b(href|src|action|formaction)="([^"]*)"/g) {
    my ($attr, $u) = ($1, $2);
    if ($u =~ m{^(?:[a-z][a-z0-9+.-]*:|//)}i) { push @p, "$b: external or absolute URL $u"; next }
    my ($path, $frag) = split /#/, $u, 2;
    $nlinks++;
    if ($path ne "") {
      my $t = File::Spec->catfile($dir, $path);
      unless (-e $t) { push @p, "$b: $attr=\"$u\" does not resolve"; next }
      if (defined $frag && $frag ne "" && $t =~ /\.(?:html|svg)$/) { $nfrag++; my $th = $html{abs_path($t)} // slurp($t); push @p, "$b: no id \"$frag\" in $path" unless $th =~ /\bid="\Q$frag\E"/ }
    } elsif (defined $frag && $frag ne "") { $nfrag++; push @p, "$b: no id \"$frag\" for $attr=\"$u\"" unless $ids{$frag} }
  }
  while ($h =~ /\b(for|aria-labelledby|aria-describedby)="([^"]*)"/g) { my $a = $1; for (split ' ', $2) { push @p, "$b: $a points to missing id $_" unless $ids{$_} } }
  push @p, "$b: style attribute"           if $h =~ /<[^>]*\sstyle="/;
  push @p, "$b: <style> block"             if $h =~ /<style\b/i;
  push @p, "$b: inline event handler"      if $h =~ /<[^>]*\son[a-z]+="/;
  push @p, "$b: script with a body"        if $h =~ /<script\b[^>]*>(?!\s*<\/script>)/;
  push @p, "$b: missing lang"              unless $h =~ /<html lang="(?:fr|en)"/;
  # tags balance (XML-style: void elements are written self-closed)
  { my @open; my $t = $h; $t =~ s/<!--.*?-->//gs; $t =~ s/<!DOCTYPE[^>]*>//i; my $err;
    while ($t =~ /<(\/?)([a-zA-Z][\w-]*)((?:"[^"]*"|[^>"])*?)(\/?)>/g) {
      my ($close, $name, $self) = ($1, lc $2, $4);
      if ($self) { next } elsif (!$close) { push @open, $name }
      else { my $top = pop @open; if (!defined $top || $top ne $name) { $err = "closing </$name> where </" . ($top // "nothing") . "> was expected"; last } }
    }
    $err //= "unclosed <$open[-1]>" if @open;
    push @p, "$b: tags do not balance: $err" if $err; }
  my $h1 = () = $h =~ /<h1\b/g;
  push @p, "$b: $h1 h1 elements (mockup pages have exactly one)" if $f =~ /^\Q$MOCK\E/ && $h1 != 1;
  # every form control has a name for assistive technology
  while ($h =~ /<(input|select|textarea)\b([^>]*)>/g) {
    my ($el, $a) = ($1, $2); next if $a =~ /type="hidden"/;
    my ($id) = $a =~ /\bid="([^"]*)"/;
    my $named = $a =~ /aria-label(?:ledby)?="/ || (defined $id && $h =~ /<label\b[^>]*\bfor="\Q$id\E"/);
    $named ||= $a =~ /type="(?:checkbox|radio)"/ && $h =~ /<label class="(?:check|switch|pick)">\s*<input\b\Q$a\E>/;
    push @p, "$b: <$el> without label (" . substr($a, 0, 50) . ")" unless $named;
  }
  while ($h =~ /<(button|a)\b([^>]*)>(.*?)<\/\1>/gs) {
    my ($el, $a, $in) = ($1, $2, $3); next if $a =~ /aria-label="/;
    (my $t = $in) =~ s/<svg\b.*?<\/svg>//gs; $t =~ s/<[^>]+>//g;
    push @p, "$b: <$el> without accessible name" unless $t =~ /\S/;
  }
}
@p ? do { bad($_) for @p } : ok("$nlinks relative links and asset paths resolve ($nfrag with a fragment), no external URL, ids unique, label and ARIA references resolve, controls and links named, tags balanced, nothing inline, one h1 per mockup page");

# 3. Icons ------------------------------------------------------------------------
print "\n3. Icons\n";
my $sprite = slurp("$DS/assets/icons.svg");
my %canon; $canon{$1} = $2 while $sprite =~ /<symbol id="(i-[\w-]+)"([^>]*>.*?)<\/symbol>/g;
my @ip; my %iused;
for my $f (sort keys %html) {
  my $h = $html{$f}; my $b = basename($f); my %here;
  $here{$1} = $2 while $h =~ /<symbol id="(i-[\w-]+)"([^>]*>.*?)<\/symbol>/g;
  for (sort keys %here) { next if $_ eq "i-paste" && $f =~ /session-paste/; push @ip, "$b: inline symbol $_ differs from or is absent in icons.svg" unless defined $canon{$_} && $canon{$_} eq $here{$_} }
  if (%here) { for (sort keys %canon) { push @ip, "$b: inline sprite lacks $_" unless $here{$_} } }
  while ($h =~ /<use href="#(i-[\w-]+)"/g) { $iused{$1}++; push @ip, "$b: <use> of undefined symbol $1" unless $here{$1} }
}
push @ip, "icon never used: $_" for grep { !$iused{$_} } sort keys %canon;
@ip ? do { bad($_) for @ip } : ok(scalar(keys %canon) . " icons in icons.svg; every inline sprite is an exact copy (i-paste extra on the deferred pages only); every <use> resolves; every icon is used");

# 4. Stylesheets -------------------------------------------------------------------
print "\n4. Stylesheets\n";
my @sp;
my $tok = nocomment($css{"css/tokens.css"});
my (%light, %dark, %alltok);
my ($darkblock) = $tok =~ /prefers-color-scheme: dark\)\s*\{\s*:root\s*\{(.*?)\}\s*\}/s;
(my $lightblock = $tok) =~ s/\@media.*//s;
$light{$1} = $2 while $lightblock =~ /(--[\w-]+):\s*([^;]+);/g;
$dark{$1}  = $2 while $darkblock  =~ /(--[\w-]+):\s*([^;]+);/g;
%alltok = %light;
my @colour = grep { $light{$_} =~ /^#[0-9a-f]{6}$/ } sort keys %light;
push @sp, "dark theme lacks $_" for grep { !defined $dark{$_} } @colour;
push @sp, "dark theme defines non-colour or unknown token $_" for grep { !defined $light{$_} || $light{$_} !~ /^#/ } sort keys %dark;
for my $name (sort keys %css) {
  my $c = nocomment($css{$name});
  my $open = () = $c =~ /\{/g; my $close = () = $c =~ /\}/g;
  push @sp, "$name: unbalanced braces ($open/$close)" if $open != $close;
  while ($c =~ /var\((--[\w-]+)/g) { push @sp, "$name: var($1) is not a token" unless $alltok{$1} || $c =~ /\Q$1\E\s*:/ }
  if ($name ne "css/tokens.css" && $name ne "review/theme-preview.css") { push @sp, "$name: hard-coded colour $1" while $c =~ /(#[0-9a-fA-F]{3,8})\b(?![^{]*\{)/g }
  while ($c =~ /content:\s*("[^"]*"|'[^']*')/g) { push @sp, "$name: text in CSS content $1" unless $1 eq '""' }
  while ($c =~ /url\(\s*"?([^")]+)"?\s*\)/g) { my $u = $1; my $base = $name eq "mockup.css" ? "$MOCK/assets" : dirname("$DS/$name"); if ($u =~ /^#(.+)/) { my $id = $1; push @sp, "$name: url($u) is not an id of the map defs in assets/body-map.svg" unless slurp("$DS/assets/body-map.svg") =~ /\bid="\Q$id\E"/; next } push @sp, "$name: url($u) does not resolve" unless $u !~ /^[a-z]+:|^\/\// && -e "$base/$u" }
  push @sp, "$name: \@import" if $c =~ /\@import/;
}
my $prodcss = nocomment($css{"css/chalker.css"});
push @sp, "token $_ is never used" for grep { my $t = $_; $prodcss !~ /var\(\Q$t\E\)/ && $tok !~ /var\(\Q$t\E\)/ && $css{"specimens/specimen.css"} !~ /var\(\Q$t\E\)/ } sort keys %light;
push @sp, "css/chalker.css: data-theme must not appear in product CSS" if $prodcss =~ /data-theme/ || $tok =~ /data-theme/;
my $prev = nocomment($css{"review/theme-preview.css"});
for my $th (["light", \%light], ["dark", \%dark]) {
  my ($block) = $prev =~ /\[data-theme="$th->[0]"\]\s*\{(.*?)\}/s; my %pv; $pv{$1} = $2 while $block =~ /(--[\w-]+):\s*([^;]+);/g;
  for (@colour) { push @sp, "theme-preview.css $th->[0] $_ = " . ($pv{$_} // "missing") . ", tokens.css = $th->[1]{$_}" unless ($pv{$_} // "") eq $th->[1]{$_} }
}
my $rgb = () = $prodcss =~ /rgba?\(/g;
@sp ? do { bad($_) for @sp } : ok(scalar(keys %light) . " tokens (" . scalar(@colour) . " colours per theme); braces balance; every var() is a token; every token is used; no hex colour outside tokens.css ($rgb rgb() literal: the dialog backdrop); no text in CSS content; url() resolves; theme-preview.css matches tokens.css; no data-theme in product CSS");

# The pages of the app and of the design system are styled by the same two files.
for my $n (qw(tokens.css chalker.css)) {
  my $app = File::Spec->catfile($DS, "..", "..", "..", "src", "Chalker.Web", "wwwroot", "css", $n);
  slurp($app) eq $css{"css/$n"} ? ok("$n is the same in the app and in the design system") : bad("$n differs between src/Chalker.Web/wwwroot/css and design-system/css");
}

# 5. Contrast ------------------------------------------------------------------------
print "\n5. Contrast (WCAG 2.x relative luminance), light / dark\n";
sub lum { my @c = map { hex($_) / 255 } ($_[0] =~ /^#(..)(..)(..)$/); @c = map { $_ <= 0.03928 ? $_ / 12.92 : (($_ + 0.055) / 1.055) ** 2.4 } @c; 0.2126 * $c[0] + 0.7152 * $c[1] + 0.0722 * $c[2] }
sub ratio { my ($a, $b) = map { lum($_) } @_; ($a, $b) = ($b, $a) if $b > $a; ($a + 0.05) / ($b + 0.05) }
# [foreground, background, minimum, what]
my @pairs = (
  ["--ink", "--bg", 7, "text on page"], ["--ink", "--surface", 7, "text on card"],
  ["--ink-2", "--bg", 7, "secondary text on page (house rule 7:1)"], ["--ink-2", "--surface", 7, "secondary text on card (house rule 7:1)"],
  ["--ink", "--info-bg", 7, "text in information alert"], ["--ink", "--ok-bg", 7, "text in success alert"],
  ["--ink", "--warn-bg", 7, "text in warning alert"], ["--ink", "--danger-bg", 7, "text in error alert, invalid field"],
  ["--on-accent", "--accent", 7, "text on accent: primary button, PR tag, PR alert"],
  ["--on-accent", "--accent-pressed", 7, "text on the primary button while pressed"],
  ["--ink", "--pressed", 7, "text on a pressed control, row or card"],
  ["--ink-2", "--pressed", 7, "secondary text on a pressed row or card (house rule 7:1)"],
  ["--inverse-ink", "--inverse-bg", 7, "text on inverse: type tag, selected segment and tab, achieved node"],
  ["--on-danger", "--danger", 4.5, "text on solid danger button"],
  ["--danger", "--bg", 4.5, "error text, danger button on page"], ["--danger", "--surface", 4.5, "error text, danger button on card"],
  ["--danger", "--danger-bg", 4.5, "error tag, icon in error alert"],
  ["--ok", "--ok-bg", 3, "icon and border of success alert"], ["--warn", "--warn-bg", 3, "icon and border of warning alert"],
  ["--info", "--info-bg", 3, "icon and border of information alert"],
  ["--skip", "--skip-bg", 3, "icon and border of the skip button of a run"],
  ["--inverse-ink", "--info", 7, "label on the blue button that starts a timer"],
  ["--ok", "--bg", 3, "success alert border against page"], ["--warn", "--bg", 3, "warning alert border against page"],
  ["--info", "--bg", 3, "information alert border against page"], ["--danger", "--bg", 3, "error border against page"],
  ["--line", "--bg", 3, "control border against page"], ["--line", "--surface", 3, "control border against card"],
  ["--ink-2", "--bg", 3, "dashed border of unavailable control, locked state"], ["--ink-2", "--surface", 3, "same, on card"],
  ["--focus", "--bg", 3, "focus ring against page"], ["--focus", "--surface", 3, "focus ring against card"],
  ["--accent-edge", "--bg", 3, "edge of accent surfaces against page"], ["--accent-edge", "--surface", 3, "edge of accent surfaces against card"],
  ["--accent-edge", "--accent", 3, "edge of accent surfaces against the accent fill"],
  ["--inverse-bg", "--surface", 3, "selected segment, achieved badge against card"],
  ["--on-accent", "--accent", 3, "tick glyph on accent in achieved node"],
  ["--ink", "--bg", 3, "tree links"],
  ["--ink", "--line-soft", 3, "progress value against its track"],
  ["--ink", "--surface", 3, "current tab-bar bar against the bar"],
  ["--rpe-ink-light", "--rpe-1", 4.5, "number 1 of the effort scale"],
  ["--rpe-ink", "--rpe-2", 4.5, "number 2 of the effort scale"],
  ["--rpe-ink", "--rpe-3", 4.5, "number 3 of the effort scale"],
  ["--rpe-ink", "--rpe-4", 4.5, "number 4 of the effort scale"],
  ["--rpe-ink", "--rpe-5", 4.5, "number 5 of the effort scale"],
  ["--rpe-ink", "--rpe-6", 4.5, "number 6 of the effort scale"],
  ["--rpe-ink", "--rpe-7", 4.5, "number 7 of the effort scale"],
  ["--rpe-ink", "--rpe-8", 4.5, "number 8 of the effort scale"],
  ["--rpe-ink-light", "--rpe-9", 4.5, "number 9 of the effort scale"],
  ["--rpe-ink-light", "--rpe-10", 4.5, "number 10 of the effort scale"],
  ["--on-rpe-ask", "--rpe-ask", 7, "button that asks for the effort of a session"],
  ["--on-rpe-ask", "--rpe-ask-pressed", 7, "the same while pressed"],
  ["--on-effort-reserve", "--effort-reserve", 7, "percentage on the green fill of an effort pill"],
  ["--on-effort-near", "--effort-near", 7, "percentage on the yellow fill of an effort pill"],
  ["--on-effort-beyond", "--effort-beyond", 7, "percentage on the red fill of an effort pill"],
  ["--load", "--surface", 3, "the session load of « Forme » and « Tendances »: its dot and the last 7 days' bars against the card"],
  ["--hrz-1", "--surface", 3, "heart rate zone 1: its bar and swatch against the card"],
  ["--hrz-2", "--surface", 3, "heart rate zone 2: its bar and swatch against the card"],
  ["--hrz-3", "--surface", 3, "heart rate zone 3: its bar and swatch against the card"],
  ["--hrz-4", "--surface", 3, "heart rate zone 4: its bar and swatch against the card"],
  ["--hrz-5", "--surface", 3, "heart rate zone 5: its bar and swatch against the card"],
);
my @decor = (
  ["--line-soft", "--surface", "row separators (decorative, not required)"],
  ["--accent", "--surface", "accent edge of the current PR row (decorative: star tag, larger load and words carry the state)"],
  ["--accent", "--bg", "accent fill against page (the --accent-edge hairline carries the boundary)"],
  ["--pressed", "--surface", "pressed fill against the resting card (feedback while held, not information)"],
  ["--effort-near", "--surface", "yellow effort fill against the card (the --line outline bounds the pill; icon and words carry the zone)"],
  ["--ink-2", "--accent", "secondary grey on accent: forbidden, remapped to --on-accent by the CSS"],
  ["--ink-2", "--info-bg", "secondary grey on a tinted alert: forbidden, remapped to --ink by the CSS"],
);
my $cf = 0;
for my $p (@pairs) {
  my ($fg, $bg, $min, $what) = @$p;
  my $l = ratio($light{$fg}, $light{$bg}); my $d = ratio($dark{$fg}, $dark{$bg});
  my $pass = $l >= $min && $d >= $min; $cf++ unless $pass;
  printf "  %s  %-14s on %-12s %5.2f / %5.2f  (min %s)  %s\n", ($pass ? "ok  " : "FAIL"), $fg, $bg, $l, $d, $min, $what;
}
$fail += $cf;
print "  Informative, no minimum:\n";
printf "  --    %-14s on %-12s %5.2f / %5.2f  %s\n", $_->[0], $_->[1], ratio($light{$_->[0]}, $light{$_->[1]}), ratio($dark{$_->[0]}, $dark{$_->[1]}), $_->[2] for @decor;
printf "  %d pairings x 2 themes checked, %d below their minimum\n", scalar @pairs, $cf;

# 6. Documentation links ------------------------------------------------------------
print "\n6. Documentation\n";
my @md = (glob("$DS/*.md"), glob("$DS/*/*.md"), "$MOCK/README.md"); my (@mp, $nmd);
for my $f (@md) {
  my $t = slurp($f); my $rel = File::Spec->abs2rel($f, "$DS/..");
  $t =~ s/```.*?```//gs;
  while ($t =~ /\]\(([^)\s]+)\)/g) {
    my $u = $1; next if $u =~ m{^https?://}; $nmd++;
    my ($path, $frag) = split /#/, $u, 2; my $target = $path eq "" ? $f : File::Spec->catfile(dirname($f), $path);
    unless (-e $target) { push @mp, "$rel: link $u does not resolve"; next }
    next unless defined $frag && $frag ne "";
    if ($target =~ /\.md$/) { my %a; for (slurp($target) =~ /^#+\s+(.+?)\s*$/mg) { my $s = lc $_; $s =~ s/[^\w\s-]//g; $s =~ s/\s/-/g; $a{$s} = 1 } push @mp, "$rel: no heading for $u" unless $a{$frag} }
    elsif ($target =~ /\.html$/) { push @mp, "$rel: no id for $u" unless slurp($target) =~ /\bid="\Q$frag\E"/ }
  }
}
@mp ? do { bad($_) for @mp } : ok(scalar(@md) . " Markdown files, $nmd relative links and anchors resolve");

print "\n" . ($fail ? "RESULT: $fail problem(s)\n" : "RESULT: all checks pass\n");
exit($fail ? 1 : 0);
